using System;
using System.Collections.Generic;
using System.IO; //for finding the folder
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
            WavHelper.WriteWav(pathFile, frequency, durationSeconds);
            //file to give to OS
            WavHelper.PlayFile(pathFile);

            return null;
        }
    }
}