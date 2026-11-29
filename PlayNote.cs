using System;
using System.Collections.Generic;
using System.Diagnostics; //for Process and ProcessStartInfo
using System.IO; //for finding the folder
using System.Text; //conver RIFF, WAVEfmt, data to ASCII for .wav file header


namespace Ck
{
    public class PlayNote : ICallable
    {       
        public int ParamsCount() => 2; // playNote(midi, seconds)
        public object? Call(Evaluator evaluator, List<object?> args)
        {
            double midi = (double)args[0]; // num of key in piano
            double duration = (double)args[1];

            //get frequency using midi
            double frequency = 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

            //path of file to send to OS
            //.Combine and .GetTempPath depends on which OS 
            string pathFile = Path.Combine(Path.GetTempPath(), "ck_note.wav");

            //header for .wav
            WriteWav(pathFile, frequency, duration);
            //file to give to OS
            PlayFile(pathFile);

            return null;
        }

        private static void PlayFile(string filePath)
        {
            //object that holds instruc for launching an external  program
            ProcessStartInfo startInfo = new ProcessStartInfo();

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