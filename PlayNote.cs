using System;
using System.Collections.Generic;
using System.Diagnostics; //for Process and ProcessStartInfo
using System.IO; //for finding the folder
using System.Text; //conver RIFF, WAVEfmt, data to ASCII for .wav file header
using System.Threading; //for Sleep


namespace Ck
{
    public class PlayNote : ICallable
    {       
        public int ParamsCount() => 2; // playNote(noteOrMidi, seconds)
        public object? Call(Evaluator evaluator, List<object?> args)
        {
            // validate duration arg to support int or double seconds
            double durationSeconds;
            if (args[1] is int dInt) //check if obj is int, if so create dInt and store there
            {
                durationSeconds = dInt;
            }
            else if (args[1] is double dDouble)
            {
                durationSeconds = dDouble;
            }
            else
            {
                throw new NativeError("playNote() expects a number for duration.");
            }

            if (durationSeconds < 0)
            {
                throw new NativeError("playNote() duration cannot be negative.");
            }

            //handle rest which freezes interpreter in ms for given duration
            object? noteOrMidiInput = args[0];

            if (noteOrMidiInput == null)
            {
                int pauseMilliseconds = (int)Math.Round(durationSeconds * 1000);
                if (pauseMilliseconds > 0)
                {
                    Thread.Sleep(pauseMilliseconds);
                }
                return null; //to not fall through
            }

            // convert ("C4" ->60) and validate pitch input (note string or MIDI 0-127)
            int midiNoteNumber = NoteHelper.ParseNoteOrMidi(noteOrMidiInput, "playNote");

            //get frequency using midiNoteNumber
            double frequency = 440.0 * Math.Pow(2.0, (midiNoteNumber - 69.0) / 12.0);

            //path of file to send to OS
            //.Combine and .GetTempPath depends on which OS 
            string pathFile = Path.Combine(Path.GetTempPath(), "ck_note.wav");

            //header for .wav
            WriteWav(pathFile, frequency, durationSeconds);
            //file to give to OS
            PlayFile(pathFile);

            return null;
        }

        private static void PlayFile(string filePath)
        {
            //configs for playing note inn bg without flashing any terminal window every note since ProcessStartInfo defaults ti that
            var startInfo = new ProcessStartInfo
            {
                UseShellExecute = false,//start the CLI player directly instead of opening a GUI media app
                CreateNoWindow = true //for running command without visibly opening terminal win
            };

            // pick the builtin CLI audio player for corr OS which is tool for hat takes file path in the terminal and outputs
            // sound directly to audio drive
            if (OperatingSystem.IsWindows())
            {
                startInfo.FileName = "powershell"; //tool to use
                startInfo.Arguments = $"-c (New-Object Media.SoundPlayer '{filePath}').PlaySync()"; //file to play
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
            //wait the note finishes before playing next one ince Process.Start runs asynchronously by default
            using var process = Process.Start(startInfo);
            process?.WaitForExit();
        }


        private static void WriteWav(string outputFilePath, double frequencyInHz, double durationInSeconds)
        {
            const int sampleRateHz = 44100;
            const short channelCount = 1;       //1=mono
            const short bitsPerSample = 16;     //16bit audio precision
            const short pcmFormatCode = 1;      // 1 for uncompressed PCM .wav since other is for diff formats like mp3
            const int fmtChunkByteSize = 16;    //standard PCM fmt subchunk size
            const int remainingHeaderBytes = 36; // 44 total header bytes - 8 bytes for RIFF+size

            int bytesPerSampleFrame = channelCount * (bitsPerSample / 8); // 2 bytes per sample
            int bytesPerSecond = sampleRateHz*bytesPerSampleFrame;  // 88,200 bytes/sec

            int totalSampleCount = (int)(sampleRateHz * durationInSeconds);
            int audioDataByteSize = totalSampleCount * bytesPerSampleFrame;

            using FileStream fileStream = new FileStream(outputFilePath, FileMode.Create);
            using BinaryWriter binaryWriter = new BinaryWriter(fileStream); //since wav format requires little endian order

            //RIFF header container:12 bytes
            binaryWriter.Write(Encoding.ASCII.GetBytes("RIFF"));
            binaryWriter.Write(remainingHeaderBytes + audioDataByteSize);
            binaryWriter.Write(Encoding.ASCII.GetBytes("WAVE"));

            //format subchunk: 24 bytes
            binaryWriter.Write(Encoding.ASCII.GetBytes("fmt "));
            binaryWriter.Write(fmtChunkByteSize);
            binaryWriter.Write(pcmFormatCode);
            binaryWriter.Write(channelCount);
            binaryWriter.Write(sampleRateHz);
            binaryWriter.Write(bytesPerSecond);
            binaryWriter.Write((short)bytesPerSampleFrame);
            binaryWriter.Write(bitsPerSample);

            //data subchunk header:8 bytes
            binaryWriter.Write(Encoding.ASCII.GetBytes("data"));
            binaryWriter.Write(audioDataByteSize);

            // eaw 16-bit PCM sin wave samples which corresponds to actial speaker vibrations
            // Math.Sin produces a wave between -1.0 and 1.0, which is then scaledto 16-bit int at 50% volume to prevent clipping
            const double volumeScale = 0.5; //50% vol

            for (int sampleIndex= 0; sampleIndex < totalSampleCount; sampleIndex++)
            {
                double elapsedSeconds= (double)sampleIndex/sampleRateHz;

                double sineWavePosition = Math.Sin(2.0 * Math.PI * frequencyInHz * elapsedSeconds); //creates pitch

                //since header promise 16 bit int header samples so convert decimal to int
                short pcmSample = (short)(sineWavePosition * short.MaxValue * volumeScale);

                binaryWriter.Write(pcmSample);
            }
        }    
    }




}