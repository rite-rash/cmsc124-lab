using System;
using System.Collections.Generic;
using System.IO; // for temp folder path
using System.Threading; // for Sleep on rest

namespace Ck
{

    // language globals for note duration in milliseconds, for use in playNote() and playSequence()
    // defined already in evaluator.cs
    // ("whole", 2000);
    // ("half", 1000);
    // ("quarter", 500);
    // ("eighth", 250);
    // ("sixteenth", 125);
    public class PlaySequence : ICallable
    {
        private const double DurationMultiplier = 0.001; // in ms

        public int ParamsCount()=> -1; // playSequence(notesArray, seconds), -1 so it can accept optional 3rd arg for print mode

        // prints a note or rest while the sequence plays
        // mode: "midi" -> 60, "note" -> C4
        private static void PrintNote(int? midiNoteNumber, string mode)
        {
            // null means rest
            if (midiNoteNumber == null)
            {
                Console.WriteLine("Playing: rest");
                return;
            }

            string output = mode == "midi"
                ? midiNoteNumber.Value.ToString()
                : NoteHelper.MidiToNote(midiNoteNumber.Value);

            Console.WriteLine($"Playing: {output}");
        }

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            // first check how many args we have
            if (args.Count < 2 || args.Count > 3)
            {
                throw new NativeError($"playSequence() expects 2 or 3 arguments, got {args.Count}.");
            }

            // make sure first arg is a list from an array literal
            if (args[0] is not List<object?> sequence)
            {
                throw new NativeError("playSequence() expects an array.");
            }

            // validate duration arg to support int secs
            double durationSeconds;
            if (args[1] is int dInt)
            {
                durationSeconds = dInt / 1000.0 * WavHelper.TempoMultiplier; // convert ms to seconds and apply speed multiplier

            }
            else
            {
                throw new NativeError("playSequence() expects a number for duration.");
            }

            if (durationSeconds < 0)
            {
                throw new NativeError("playSequence() duration cannot be negative.");
            }

            // optional 3rd arg to print note or midi
            string? printMode = null;
            if (args.Count >= 3 && args[2] != null)
            {
                if (args[2] is string modeArg)
                {
                    string m = modeArg.Trim().ToLowerInvariant();
                    if (m != "midi" && m != "note")
                    {
                        throw new NativeError("playSequence() third argument must be \"midi\" or \"note\".");
                    }
                    printMode = m;
                }
                else
                {
                    throw new NativeError("playSequence() third argument must be \"midi\" or \"note\".");
                }
            }

            // path of file to send to OS
            string pathFile = Path.Combine(Path.GetTempPath(), "ck_sequence.wav");

            foreach (var item in sequence)
            {
                // handle rest by pausing in ms 
                if (item == null)
                {
                    if (printMode != null)
                    {
                        PrintNote(null, printMode);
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

                if (printMode != null)
                {
                    PrintNote(midiNoteNumber, printMode);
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