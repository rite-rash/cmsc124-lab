namespace Ck
{

    // error message helper
    public class NativeError : Exception
    {
        public NativeError(string message) : base(message) { }
    }

    // helper to auto convert midi <===> note 
    internal static class NoteHelper
    {
        private static bool IsValidInteger(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;

            int startIndex = 0;
            if (text[0] == '-')
            {
                if (text.Length == 1) return false;
                startIndex = 1;
            }

            for (int i = startIndex; i < text.Length; i++)
            {
                if (text[i] < '0' || text[i] > '9') return false;
            }

            return true;
        }
        private static readonly string[] Names =
            { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        private static readonly Dictionary<string, int> Semitones = new(StringComparer.OrdinalIgnoreCase)
        {
            { "C", 0 },
            { "C#", 1 }, { "DB", 1 },
            { "D", 2 },
            { "D#", 3 }, { "EB", 3 },
            { "E", 4 },
            { "F", 5 },
            { "F#", 6 }, { "GB", 6 },
            { "G", 7 },
            { "G#", 8 }, { "AB", 8 },
            { "A", 9 },
            { "A#", 10 }, { "BB", 10 },
            { "B", 11 }
        };

        // make sure the given num is a playable midi note (0-127)
        public static int ValidateMidi(int n)
        {
            if (n < 0 || n > 127)
                throw new NativeError("Expected a MIDI value from 0 to 127.");

            return n;
        }


        // convert a midi num (60) to a note name ("C4")
        public static string MidiToNote(int d)
        {
            int n = ValidateMidi(d);
            return Names[n % 12] + (n / 12 - 1);
        }

        // convert note name ("C4" or "Bb3") to a MIDI num (60 or 58)

        public static int NoteToMidi(string note)
        {
            if (string.IsNullOrWhiteSpace(note))
                throw new NativeError("Note string cannot be empty.");

            string trimmed = note.Trim();
            int splitIndex = 1;

            // check if the given note has a sharp or flat as 2nd char
            if (trimmed.Length > 1 && (trimmed[1] == '#' || trimmed[1] == 'b' || trimmed[1] == 'B')){
                splitIndex = 2;
            }

            string pitchPart = trimmed.Substring(0, splitIndex).ToUpper(); // C of C4, F# of F#4
            string octavePart = trimmed.Substring(splitIndex);             // 4 of C4, 4 of F#4

            // check pitchPart using ContainsKey before accessing Semitones[pitchPart]
            if (!Semitones.ContainsKey(pitchPart)) //check if part in semitones
            {
                throw new NativeError($"Invalid note pitch: '{pitchPart}' in '{note}'.");
            }
            int semitoneIndex = Semitones[pitchPart];

            // check octavePart manually (supports optional leading '-' like "-1")
            //handle for missing octave 
            if (string.IsNullOrEmpty(octavePart))
            {
                throw new NativeError($"Missing octave number in note '{note}' (e.g., 'C4').");
            }
            //reject nonint octaves
            if (!IsValidInteger(octavePart))
            {
                throw new NativeError($"Invalid octave '{octavePart}' in note '{note}'.");
            }
            int octave = int.Parse(octavePart);

            int midi = (octave + 1) * 12 + semitoneIndex;
            return ValidateMidi(midi);
        }

        // accepts either a MIDI number (60) or a note string ("C4")
        public static int ParseNoteOrMidi(object? arg, string funcName)
        {
            return arg switch
            {
                int d => ValidateMidi(d),
                string s => NoteToMidi(s),
                _ => throw new NativeError($"{funcName}() expects a MIDI number (0-127) or note string (e.g., \"C4\").")
            };
        }
    }

// ------------ NATIVE (Note Output) FUNCTIONS --------------

    // convert MIDI to note string
    public class NoteFunction : ICallable
    {
        public int ParamsCount() => 1; // note(midiNumber)

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            if (args[0] is not int n)
                throw new NativeError("note() expects an integer.");

            return NoteHelper.MidiToNote(n);
        }
    }

    // convert note string to MIDI
    public class MidiFunction : ICallable
    {
        public int ParamsCount() => 1; // midi(noteString)

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            if (args[0] is not string note)
                throw new NativeError("midi() expects a note string.");

            return NoteHelper.NoteToMidi(note);
        }
    }

    // FINE SHIFT
    // shift a note strong OR MIDI int up or down by individual semitone (think a piano key)
    // returned result in SAME format
    public class TransposeFunction : ICallable
    {
        public int ParamsCount() => 2; // transpose(noteOrMidi, semitones)

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            // validate the 2nd argument (how many semitones to shift (accepts negative))
            if (args[1] is not int semitones)
            {
                throw new NativeError("transpose() expects an integer for semitones.");
            }

            // convert the 1st argument into a MIDI int
            int midi = NoteHelper.ParseNoteOrMidi(args[0], "transpose");

            // add semitones and verify the result is still within 0-127
            int result = NoteHelper.ValidateMidi(midi + semitones);

            // return in the SAME format as the input
            return args[0] is string ? NoteHelper.MidiToNote(result) : result;
        }
    }

    // COARSE SHIFT
    // logic is like transpose, except shifts by a full octave
    // also safely ignores 'rest' (null) so silent tracks don't throw errors.
    public class OctaveFunction : ICallable
    {
        public int ParamsCount() => 2; // octave(noteOrMidiOrRest, octaveShift)

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            // validate the 2nd argument (how many octaves to shift)
            if (args[1] is not int shift)
            {
                throw new NativeError("octave() expects an integer for the octave shift.");
            }

            // check if the 1st argument is 'rest' (null), keep it as 'rest'
            if (args[0] is null)
            {
                return null;
            }

            // convert the 1st argument into a MIDI int
            int midi = NoteHelper.ParseNoteOrMidi(args[0], "octave");

            int result = NoteHelper.ValidateMidi(midi + (shift * 12));

            return args[0] is string ? NoteHelper.MidiToNote(result) : result;
        }
    }

}