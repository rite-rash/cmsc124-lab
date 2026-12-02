using System;
using System.Collections.Generic;

namespace Ck
{
    //returns current time in seconds as an int
    public class Clock : ICallable
    {
        public int ParamsCount() => 0;

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            return (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
    }
}