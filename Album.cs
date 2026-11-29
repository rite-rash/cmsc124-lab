using System;
using System.Collections.Generic;

namespace Ck
{
    // unwind the call stack when 'release' executes inside an album
    public class ReleaseException : Exception
    {
        public object? Value { get; }
        public ReleaseException(object? value) : base()
        {
            Value = value;
        }
    }

    public class AlbumFunction : ICallable
    {
        private readonly AlbumStatement _declaration;
        private readonly Environment _closure;

        public AlbumFunction(AlbumStatement declaration, Environment closure)
        {
            _declaration = declaration;
            _closure = closure;
        }

        public int ParamsCount() => _declaration.Params.Count;

        public object? Call(Evaluator evaluator, List<object?> args)
        {
            // Create a fresh environment linked to the closure where this album was defined
            Environment environment = new Environment(_closure);

            for (int i = 0; i < _declaration.Params.Count; i++)
            {
                environment.define(_declaration.Params[i], args[i]);
            }

            try
            {
                evaluator.executeBlock(_declaration.Body, environment);
            }
            catch (ReleaseException releaseValue)
            {
                return releaseValue.Value;
            }

            // if the album finishes without hitting 'release', return rest (null)
            return null;
        }

        public override string ToString() => $"<album {_declaration.Name.Lexeme}>";
    }
}
