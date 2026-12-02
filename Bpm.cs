using System.Collections.Generic;

namespace Ck
{
    public class BpmFunction : ICallable
    {
        public int ParamsCount() => 1; // bpm(beatsPerMinute)

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            // validate tempo arg to support int bpm
            if (args[0] is not int tempo || tempo <= 0)
                throw new NativeError("bpm() expects a positive integer tempo.");

            // set the global tempo multiplier based on the provided BPM
            WavHelper.TempoMultiplier = 120.0 / tempo;
            return null;
        }
}
}