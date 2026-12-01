using System;
using System.Collections.Generic;
using System.IO; // for temp folder path
using System.Threading; // for Sleep on rest

namespace Ck
{
    public class PlaySequence : ICallable
    {
        private const double DurationMultiplier = 0.25;

        public int ParamsCount()=> 2; // playSequence(notesArray, seconds)

        // prints a note or rest while the sequence plays, not passing any means rest
        private static void PrintNote(object? item, int? midiNoteNumber = null)
        {
            // null means rest
            if (item == null)
            {
                Console.WriteLine("Playing: rest");
                return;
            }
            //print note
            Console.WriteLine($"Playing: {item}");
        }

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            // make sure first arg is a list from an array literal
            if (args[0] is not List<object?> sequence)
            {
                throw new NativeError("playSequence() expects an array.");
            }

            // validate duration arg to support int secs
            double durationSeconds;
            if (args[1] is int dInt)
            {
                durationSeconds = dInt * DurationMultiplier;
            }
            else
            {
                throw new NativeError("playSequence() expects a number for duration.");
            }

            if (durationSeconds < 0)
            {
                throw new NativeError("playSequence() duration cannot be negative.");
            }

            
            bool printNote = false;
            if (args.Count >= 3 && args[2] is bool b)
            {
                printNote = b;
            }
            else if (args.Count >= 3 && args[2] != null)
            {
                throw new NativeError("playSequence() expects a boolean for printNote");
            }

            // path of file to send to OS
            string pathFile = Path.Combine(Path.GetTempPath(), "ck_sequence.wav");

            foreach (var item in sequence)
            {
                // handle rest by pausing in ms 
                if (item == null)
                {
                    if (printNote)
                    {
                        PrintNote(null);
                    }
                    int pauseMilliseconds = (int)Math.Round(durationSeconds * 1000);
                    if (pauseMilliseconds > 0)
                    {
                        Thread.Sleep(pauseMilliseconds);
                    }
                    continue;
                }

                // // convert ("C4" ->60) and validate pitch input (note string or MIDI 0-127)
                int midiNoteNumber = NoteHelper.ParseNoteOrMidi(item, "playSequence");

                //get frequency using midiNoteNumber
                double frequency = 440.0 * Math.Pow(2.0, (midiNoteNumber - 69.0) / 12.0);

                if (printNote)
                {
                    PrintNote(item, midiNoteNumber);
                }

                //\header for .wav
                WavHelper.WriteWav(pathFile, frequency, durationSeconds);
                //file to give to OS
                WavHelper.PlayFile(pathFile);
            }

            return null;
        }
    }
}