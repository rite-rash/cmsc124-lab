// DESCRIPTION: traverses the AST and computes actual values

using System;
using System.Collections.Generic;

namespace Ck
{
    public class Evaluator
    {
        // -------- HELPERS --------
        //new environment for variable storage, stays alive as long as evaluator is alive, so variables can be stored and retrieved
        // private Environment environment = new Environment();

        // stores global variables and native functions
        public readonly Environment Globals = new Environment();
        private Environment _environment;   //move pointer to currently active scope

        //starts at global and preloads native fnctions
        public Evaluator()
        {
            _environment = Globals;

            // global vars
            // note duration in milliseconds, for use in playNote() and playSequence()
            Globals.define("whole", 2000);
            Globals.define("half", 1000);
            Globals.define("quarter", 500);
            Globals.define("eighth", 250);
            Globals.define("sixteenth", 125);

            // global native functions
            Globals.define("clock", new Clock());
            Globals.define("playNote", new PlayNote());
            Globals.define("playSequence", new PlaySequence());
            Globals.define("bpm", new BpmFunction());
            Globals.define("note", new NoteFunction());
            Globals.define("midi", new MidiFunction());
            Globals.define("transpose", new TransposeFunction());
            Globals.define("octave", new OctaveFunction());
        }

        private int _callDepth = 0;     // for stack overflow prevention

        private object? evalCall(Call expr)
        {
            //search for Icallable object which is the native func
            object? callee = evaluate(expr.Callee);
            //ca pass expressions in func
            List<object?> args = new List<object?>();
            //iterate through the passed AST nodes then collect them to args
            foreach (var argument in expr.Args) // change to expr.Arguments if named Arguments in Node.cs
            {
                args.Add(evaluate(argument));
            }
            //Cast as ICallable
            //if so it means it's native otherwise could be int, string, null then just return null
            ICallable? function = callee as ICallable;
            if (function == null)
            {
                throw new RuntimeError(expr.Paren, "Can only call albums.");
            }
            //check for arity
            //allow opt 3 
            if (function.ParamsCount() != -1 && args.Count != function.ParamsCount())
            {
                throw new RuntimeError(
                    expr.Paren,
                    $"Expected {function.ParamsCount()} arguments but got {args.Count}."
                );
            }
            //run func and return result- hanlde NativeError into RuntimeError so line numbers are reported

            if (++_callDepth > 500)
            {
                _callDepth--;
                throw new RuntimeError(expr.Paren, "Maximum recursion depth exceeded.");    // prevents overflow, but still allows for recursion
            }
            try
            {
                return function.Call(this, args);
            }
            catch (NativeError e)
            {
                //since funcs calls are not symbols that can be attached on call nodes and given all func calls have closing paren
                //use that to detect line for reporting errorz
                throw new RuntimeError(expr.Paren, e.Message);
            }
            finally
            {
                _callDepth--;
            }
        }



        //check if value is truthy
        private bool isTruthy(object? v)
        {
            if (v == null)
                return false;     //rest or null
            if (v is bool b)
                return b;       //live/mute or true/false
            return true;        //default
        }

        private bool isEqual(object? a, object? b)
        {
            if (a is int d && b is string s)
                return int.TryParse(s, out var n) && d == n; // tries to parse string to number and compares it
            if (a is string && b is int)
                return isEqual(b, a);
            return Equals(a, b);
        }

        //check node type, recursion
        public object? evaluate(Node node)
        {
            switch (node)
            {
                case Call c: return evalCall(c);
                case Literal l: return l.Value;
                case Grouping g: return evaluate(g.Expression);
                case Binary b: return evalBinary(b);
                case Unary u: return evalUnary(u);
                case Variable v: return _environment.get(v.Name);
                case Assign a:
                    {
                        object? value = evaluate(a.Value);
                        _environment.assign(a.Name, value);
                        return value;
                    }
                case ArrayExpr arr:
                {
                    var list = new List<object?>();
                    foreach (var element in arr.Elements)
                    {
                        list.Add(evaluate(element));
                    }
                    return list;
                }
                default: throw new InvalidOperationException("Evaluator: unknown node " + node?.GetType().Name);
            }
        }

        private object? evalBinary(Binary b)
        {
            Token op = b.Operator;
            if (op.Type == TokenType.SOLO)
            {
                object? l = evaluate(b.Left);
                if (isTruthy(l)) return l; //short-circuit when left is truthy
                return evaluate(b.Right);
            }

            if (op.Type == TokenType.CHORD)
            {
                object? l = evaluate(b.Left);
                if (!isTruthy(l)) return l; //short-circuit when left is falsey
                return evaluate(b.Right);
            }



            //evaluate both sides first
            object? left = evaluate(b.Left);
            object? right = evaluate(b.Right);
            switch (op.Type)
            {
                case TokenType.MIX:
                    if (left is int && right is int) return (int)left! + (int)right!;
                    if (left is string || right is string) return stringify(left) + stringify(right);
                    throw new RuntimeError(op, "Operands must be two numbers, or at least one string.");
                case TokenType.MINUS: checkNumberOperands(op, left, right); return (int)left! - (int)right!;
                case TokenType.STAR: checkNumberOperands(op, left, right); return (int)left! * (int)right!;
                case TokenType.SLASH:
                    checkNumberOperands(op, left, right);
                    if ((int)right! == 0) throw new RuntimeError(op, "Division by zero.");
                    return (int)left! / (int)right!;
                case TokenType.GREATER: checkNumberOperands(op, left, right); return (int)left! > (int)right!;
                case TokenType.GREATER_EQUAL: checkNumberOperands(op, left, right); return (int)left! >= (int)right!;
                case TokenType.LESS: checkNumberOperands(op, left, right); return (int)left! < (int)right!;
                case TokenType.LESS_EQUAL: checkNumberOperands(op, left, right); return (int)left! <= (int)right!;
                case TokenType.EQUAL_EQUAL: return isEqual(left, right);
                case TokenType.CHECK_IF: return !isEqual(left, right);
            }
            throw new RuntimeError(op, "Unknown binary operator.");
        }

        private object? evalUnary(Unary u)
        {
            object? right = evaluate(u.Right);
            switch (u.Operator.Type)
            {
                case TokenType.MINUS:
                    if (right is int d) return -d;
                    throw new RuntimeError(u.Operator, "Operand must be a number.");
                case TokenType.BANG:
                    return !isTruthy(right); //negate
            }
            throw new RuntimeError(u.Operator, "Unknown unary operator.");
        }

        private void checkNumberOperands(Token op, object? left, object? right)
        {
            if (left is int && right is int) return;
            throw new RuntimeError(op, "Operands must be numbers.");
        }

        //handles only a node
        public string? interpret(Node node)
        {
            try { return stringify(evaluate(node)); }
            catch (RuntimeError e)
            {
                Errors.ReportRuntimeError(e.Operator.Line, e.Message);
                return null;
            }
        }


    private void run(Statement statement)
    {
        switch (statement)
        {
            case StreamStatement ss:
                Console.WriteLine(stringify(evaluate(ss.Expression)));
                break;
            case ExpressionStatement es:
                evaluate(es.Expression);
                break;
            case IfStatement ifs:
                if (isTruthy(evaluate(ifs.Condition))) run(ifs.IfBranch);
                else if (ifs.ElseBranch != null) run(ifs.ElseBranch);
                break;
            case TrackStatement ts:
            {
                object? value = ts.Initializer == null ? null : evaluate(ts.Initializer);
                _environment.define(ts.Name, value);
                break;
            }
            case BlockStatement bs:
                executeBlock(bs.Statements, new Environment(_environment));
                break;
            case WhileStatement ws:
                while (isTruthy(evaluate(ws.Condition))) run(ws.Body);
                break;
            case AlbumStatement als:
            {
                // captures current environment for lexical closures
                AlbumFunction function = new AlbumFunction(als, _environment);
                _environment.define(als.Name, function);
                break;
            }
            case ReleaseStatement rs:
            {
                object? value = rs.Value == null ? null : evaluate(rs.Value);
                throw new ReleaseException(value);
            }

            default:
                throw new InvalidOperationException("Evaluator: Detected unknown type of statement " + statement?.GetType().Name);
        }
    }

    public void executeBlock(List<Statement> statements, Environment blockEnv)
    {
        var previous = _environment;
        try
        {
            _environment = blockEnv;
            foreach (var s in statements) run(s);
        }
        finally { _environment = previous; }
    }

    public bool execute(Statement statement)
    {
        try { run(statement); return true; }
        catch (RuntimeError e)
        {
            Errors.ReportRuntimeError(e.Operator.Line, e.Message);
            return false;
        }
    }


        //handles multiple statements and stops when the execute flag is false
        //bool return type to indicate if the execution was successful or not so Program.cs can exit with a non-zero code
        public bool interpret(List<Statement> statements)
        {
            foreach (var statement in statements)
            {
                if (!execute(statement)) 
                    return false;
            }
            return true;
        }
            



        private string stringify(object? v)
        {
            if (v == null) return "rest";
            if (v is bool b) return b ? "live" : "mute";
            if (v is List<object?> list)
            {
                var parts = new List<string>(); //temp list for string ver of each element
                foreach (var item in list) //call stringify to each time
                {
                    parts.Add(stringify(item));
                }
                return "[" + string.Join(", ", parts) + "]";
            }


            return v.ToString() ?? "";     // strings print without quotes, removed double conversion
        }
    }
    
    public class RuntimeError : Exception
    {
        public Token Operator;
        public RuntimeError(Token op, string message) : base(message)
        {
            Operator = op;
        }
    }
}