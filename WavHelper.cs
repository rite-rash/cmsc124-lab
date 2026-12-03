

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Ck
{
    public static class WavHelper
    {

        // ===================== speed multiplier =================== //
        public static double TempoMultiplier { get; set; } = 1.0;

        // ===================== WAV FILE CREATION =================== //

        [DllImport("winmm.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);

        public static void WriteWav(string outputFilePath, double frequencyInHz, double durationInSeconds, double volumeScale = 0.5)
        {
            const int sampleRateHz = 44100;
            const short channelCount = 1;       // 1 = mono
            const short bitsPerSample = 16;     // 16-bit audio precision
            const short pcmFormatCode = 1;      // 1 for uncompressed PCM .wav since other is for diff formats like mp3
            const int fmtChunkByteSize = 16;    // standard PCM fmt subchunk size
            const int remainingHeaderBytes = 36; // 44 total header bytes - 8 bytes for RIFF+size
            

            int bytesPerSampleFrame = channelCount * (bitsPerSample / 8); // 2 bytes per sample
            int bytesPerSecond = sampleRateHz * bytesPerSampleFrame;      // 88,200 bytes/sec

            int totalSampleCount = (int)(sampleRateHz * durationInSeconds);
            int audioDataByteSize = totalSampleCount * bytesPerSampleFrame;

            using FileStream fileStream = new FileStream(outputFilePath, FileMode.Create);
            using BinaryWriter binaryWriter = new BinaryWriter(fileStream); // since wav format requires little endian order

            // RIFF header container: 12 bytes
            binaryWriter.Write(Encoding.ASCII.GetBytes("RIFF"));
            binaryWriter.Write(remainingHeaderBytes + audioDataByteSize);
            binaryWriter.Write(Encoding.ASCII.GetBytes("WAVE"));

            // format subchunk: 24 bytes
            binaryWriter.Write(Encoding.ASCII.GetBytes("fmt "));
            binaryWriter.Write(fmtChunkByteSize);
            binaryWriter.Write(pcmFormatCode);
            binaryWriter.Write(channelCount);
            binaryWriter.Write(sampleRateHz);
            binaryWriter.Write(bytesPerSecond);
            binaryWriter.Write((short)bytesPerSampleFrame);
            binaryWriter.Write(bitsPerSample);

            // data subchunk header: 8 bytes
            binaryWriter.Write(Encoding.ASCII.GetBytes("data"));
            binaryWriter.Write(audioDataByteSize);

            // raw 16-bit PCM sine wave samples which correspond to actual speaker vibrations
            // Math.Sin produces a wave between -1.0 and 1.0, which is then scaled to 16-bit int to prevent clipping
            for (int sampleIndex = 0; sampleIndex < totalSampleCount; sampleIndex++)
            {
                double elapsedSeconds = (double)sampleIndex / sampleRateHz;

                double sineWavePosition = Math.Sin(2.0 * Math.PI * frequencyInHz * elapsedSeconds); // creates pitch

                // since header promises 16-bit int samples, convert decimal to short
                short pcmSample = (short)(sineWavePosition * short.MaxValue * volumeScale);

                binaryWriter.Write(pcmSample);
            }
        }

        public static void PlayFile(string filePath)
        {
            // configs for playing note in bg without flashing any terminal window every note since ProcessStartInfo defaults to that
            var startInfo = new ProcessStartInfo
            {
                UseShellExecute = false, // start the CLI player directly instead of opening a GUI media app
                CreateNoWindow = true    // for running command without visibly opening terminal win
            };

            // pick the builtin CLI audio player for corr OS which takes file path in the terminal and outputs
            // sound directly to audio driver, disregarding the need for powershell to start up
            // makes it faster
            if (OperatingSystem.IsWindows())
            {
                // SND_FILENAME (0x00020000) | SND_SYNC (0x0000) — plays synchronously in-process with ZERO startup lag!
                PlaySound(filePath, IntPtr.Zero, 0x00020000);
                return;
            }

            else if (OperatingSystem.IsMacOS())
            {
                startInfo.FileName = "afplay";
                startInfo.Arguments = $"\"{filePath}\"";
            }
            else if (OperatingSystem.IsLinux())
            {
                startInfo.FileName = "aplay";
                startInfo.Arguments = $"\"{filePath}\"";
            }
            else {
                return; // unsupported OS, do nothing, for CI flow tests
            }

            try{
            // wait until the note finishes before playing next one since Process.Start runs asynchronously by default
            using var process = Process.Start(startInfo);
            process?.WaitForExit();
            }
            catch (Win32Exception)
            {
                // don't bother playing if the OS doesn't have a builtin audio player, just skip it
            }
        }
    }
}