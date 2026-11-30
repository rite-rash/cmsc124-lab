using System;
using System.Collections.Generic;


namespace Ck
{
    public class Parser
    {
        private readonly List<Token> tokens;
        private readonly List<HashSet<string>> scopes = new() { new HashSet<string>() }; //List of sets to represent scopes
        private int current = 0;



        public Parser(List<Token> tokens)
        {
            this.tokens = tokens;
        }

        // --------- HELPERS -------
        private Token peek()
        {
            return tokens[current];
        }

        private Token previous()
        {
            return tokens[current - 1];
        }

        private bool atEnd()
        {
            return peek().Type == TokenType.EOF;
        }

        private Token advance()
        {
            if (!atEnd())
            {
                current++;
            }
            return previous();

        }

        private bool matchSameLine(params TokenType[] types)
        {
            if (!atEnd() && peek().Line != previous().Line)
                return false;
            return match(types);
        }

        private bool check(TokenType type)
        {
            if (atEnd())
            {
                return false;
            }
            else
            {
                return peek().Type == type;
            }
        }

        private bool match(params TokenType[] types)
        {
            foreach (TokenType t in types)
            {
                if (check(t))
                {
                    advance();
                    return true;
                }
            }

            return false;
        }

        //allow errors to be reported and then continue parsing, instead of stopping at the first error
        private void synchronize()
        {
            advance();   // guarantees progress, so no infinite loop
            while (!atEnd())
            {
                if (previous().Type == TokenType.SEMICOLON) return;
                switch (peek().Type)
                {
                    case TokenType.TRACK:
                    case TokenType.STREAM:
                    case TokenType.LEFT_BRACE:
                    case TokenType.RIGHT_BRACE:
                    case TokenType.WHILE:
                    case TokenType.ALBUM:
                    case TokenType.RELEASE:
                        return;
                }
                advance();
                }
        }

        //provide msg if not match
        private Token consume(TokenType type, String msg)
        {
            if (check(type)) return advance();
            Errors.ReportStaticError(peek().Line, msg);
            throw new Exception(msg);
        }


        //------- RULES ------
        private Node expression() => assignment();

        private Node assignment()
        {
            Node expr = logicOr();

            if (match(TokenType.EQUAL))
            {
                Token equals = previous();
                Node value = assignment();   // right-recursive, so a = b = 3 works

                if (expr is Variable v)
                    return new Assign(v.Name, value);

                Errors.ReportStaticError(equals.Line, "Invalid assignment target.");
            }
            return expr;
        }

        //under equality grammar
        private Node logicOr()
        {
            Node expr = logicAnd();
            while (match(TokenType.SOLO))
            {
                Token op = previous();
                Node right = logicAnd();
                expr = new Binary(expr, op, right);
            }
            return expr;
        }

        private Node logicAnd()
        {
            Node expr = equality();
            while (match(TokenType.CHORD))
            {
                Token op = previous();
                Node right = equality();
                expr = new Binary(expr, op, right);
            }
            return expr;
        }

        private Node equality()
        {
            Node expr = comparison();
            while (match(TokenType.CHECK_IF, TokenType.EQUAL_EQUAL))
            {
                Token op = previous();
                Node right = comparison();
                expr = new Binary(expr, op, right);
            }
            return expr;
        }

        private Node comparison()
        {
            Node expr = term();
            while (match(TokenType.GREATER, TokenType.GREATER_EQUAL,
                        TokenType.LESS, TokenType.LESS_EQUAL))
            {
                Token op = previous();
                Node right = term();
                expr = new Binary(expr, op, right);
            }
            return expr;
        }

        private Node term()
        {
            Node expr = factor();
            while (matchSameLine(TokenType.MINUS, TokenType.MIX))
            {
                Token op = previous();
                Node right = factor();
                expr = new Binary(expr, op, right);
            }

            return expr;
        }


        private Node factor()
        {
            Node expr = unary();
            while (match(TokenType.SLASH, TokenType.STAR))
            {
                Token op = previous();
                Node right = unary();
                expr = new Binary(expr, op, right);
            }
            return expr;
        }


        private Node unary()
        {
            if (match(TokenType.BANG, TokenType.MINUS))
            {
                Token op = previous();
                Node right = unary();
                return new Unary(op, right);
            }
            return call(); // since call is has higher precedence
        }

        private Node call()
        {
            Node expr = primary(); //get callee first

            while (true)
            {
                //pass expr as a callee parameter
                if (match(TokenType.LEFT_PAREN)) 
                {
                    expr = finishCall(expr);
                }
                else
                {
                    break;
                }
            }

            return expr;
        }
        //gets all argyments in call and bundle to node
        private Node finishCall(Node callee)
        {
            List<Node> args = new List<Node>();

            if (!check(TokenType.RIGHT_PAREN))
            {
                do
                {
                    if (args.Count >= 255)
                    {
                        Errors.ReportStaticError(peek().Line, "Can't have more than 255 arguments.");
                    }
                    args.Add(expression());
                }
                while (match(TokenType.COMMA));
            }

            Token paren = consume(TokenType.RIGHT_PAREN, "Expected ')' after arguments.");
            return new Call(callee, paren, args);
        }


        private Node primary()
        {
            //mark the node as a literal if it's a number or a string
            if (match(TokenType.LIVE)) return new Literal(true);
            if (match(TokenType.MUTE)) return new Literal(false);
            if (match(TokenType.REST)) return new Literal(null);
            

            if (match(TokenType.BEAT, TokenType.LYRIC))
            {
                return new Literal(previous().Literal);
            }

            //makes x a variable if it matches a label token,
            //then creates a new variable node with same label
            if (match(TokenType.LABEL)) return new Variable(previous());

            // tries to group and create expression of valid when seen open paren
            if (match(TokenType.LEFT_PAREN))
            {
                Node exp = expression();
                consume(TokenType.RIGHT_PAREN, "Expected ')' after expression"); // consume until closiing paren found
                Node newExpression = new Grouping(exp);
                return newExpression;
            }
            if (match(TokenType.LEFT_BRACKET))
            {
                List<Node> elements = new List<Node>();
                if (!check(TokenType.RIGHT_BRACKET))
                {
                    do
                    {
                        elements.Add(expression());
                    }
                    while (match(TokenType.COMMA));
                }
                consume(TokenType.RIGHT_BRACKET, "Expected ']' after array elements.");
                return new ArrayExpr(elements);
            }

            //if none matched
            Errors.ReportStaticError(peek().Line, "Expected expression.");
            throw new Exception("Expected expression.");
        }

        // -------- STATEMENT RULES --------
        private Statement? declaration()
        {
                try
                {
                    if (match(TokenType.ALBUM)) return albumDeclaration();
                    if (match(TokenType.TRACK)) return varDeclaration();
                    return statement();
                }
        catch (Exception)
        {
            synchronize();
            return null;
        }
}

        private Statement varDeclaration()
        {
            Token name = consume(TokenType.LABEL, "Expected variable name.");
            Node? initializer = null;
            if (match(TokenType.EQUAL)) initializer = expression();
            consume(TokenType.SEMICOLON, "Expected ';' after variable declaration.");
            declare(name);
            return new TrackStatement(name, initializer);
        }

        private Statement statement()
        {
            //for conditionals
            if (match(TokenType.IF))
            {
                return ifStatement();
            }

            // for loops
            if (match(TokenType.WHILE)) return whileStatement();
            if (match(TokenType.FOR)) return forStatement();


            if (match(TokenType.STREAM))
            {
                Node value = expression();
                consume(TokenType.SEMICOLON, "Expected ';' after value.");
                return new StreamStatement(value);
            }

            if (match(TokenType.RELEASE))
            {
                Token keyword = previous();
                Node? value = null;
                if (!check(TokenType.SEMICOLON))
                {
                    value = expression();
                }
                consume(TokenType.SEMICOLON, "Expected ';' after release value.");
                return new ReleaseStatement(keyword, value);
            }

            if (match(TokenType.LEFT_BRACE)) return block();
            return expressionStatement();


        }

        //different types of statements, like print, expression, block, if, while



        private Statement expressionStatement()
        {
            Node expr = expression();
            consume(TokenType.SEMICOLON, "Expected ';' after expression.");
            return new ExpressionStatement(expr);
        }

        private Statement block()
        {
            var stmts = new List<Statement>();
            scopes.Add(new HashSet<string>());
            try
            {
                while (!check(TokenType.RIGHT_BRACE) && !atEnd())
                {
                    var d = declaration();
                    if (d != null) stmts.Add(d);
                }
                consume(TokenType.RIGHT_BRACE, "Expected '}' after block.");
            }
            finally { scopes.RemoveAt(scopes.Count - 1); }
            return new BlockStatement(stmts);
        }
        //conditional statament
        private Statement ifStatement()
        {

            consume(TokenType.LEFT_PAREN, "Expected '(' after if statement");
            Node condition = expression();
            consume(TokenType.RIGHT_PAREN, "Expected ')' after conditionn");

            Statement ifBranch = statement();
            Statement? elseBranch = null; //default is null since optional

            if (match(TokenType.ELSE))
                {
                    elseBranch = statement(); 
                }

                return new IfStatement(condition, ifBranch, elseBranch);
        }

        private Statement whileStatement()
        {
            consume(TokenType.LEFT_PAREN, "Expected '(' after 'while'.");
            Node cond = expression();
            consume(TokenType.RIGHT_PAREN, "Expected ')' after condition.");
            return new WhileStatement(cond, statement());
        }

        private Statement forStatement()
        {
            consume(TokenType.LEFT_PAREN, "Expected '(' after 'for'.");

            //outer block scope for the for loop, so that variables declared in the for loop are scoped to the loop
            scopes.Add(new HashSet<string>());
            try
            {
                //1. initializer (optional)
                Statement? init;
                if (match(TokenType.SEMICOLON)) init = null;
                else if (match(TokenType.TRACK)) init = varDeclaration();   //consumes its own ';'
                else init = expressionStatement();                          //consumes its own ';'

                //2. condition (optional)
                Node? cond = null;
                if (!check(TokenType.SEMICOLON)) cond = expression();
                consume(TokenType.SEMICOLON, "Expected ';' after loop condition.");

                //3. increment (optional)
                Node? incr = null;
                if (!check(TokenType.RIGHT_PAREN)) incr = expression();
                consume(TokenType.RIGHT_PAREN, "Expected ')' after for clauses.");

                //4. body
                Statement body = statement();

                //act as for loop is a while loop, with the increment at the end of the body, and the condition as the while condition
                if (incr != null)
                    body = new BlockStatement(new List<Statement> { body, new ExpressionStatement(incr) });

                body = new WhileStatement(cond ?? new Literal(true), body);

                if (init != null)
                    body = new BlockStatement(new List<Statement> { init, body });

                return body;
            }
            finally { scopes.RemoveAt(scopes.Count - 1); }
        }

        private Statement albumDeclaration()
        {
            Token name = consume(TokenType.LABEL, "Expected album name.");
            declare(name); // register album name in the current scope

            consume(TokenType.LEFT_PAREN, "Expected '(' after album name.");
            List<Token> parameters = new List<Token>();

            if (!check(TokenType.RIGHT_PAREN))
            {
                do
                {
                    if (parameters.Count >= 255)
                    {
                        Errors.ReportStaticError(peek().Line, "Can't have more than 255 parameters.");
                    }
                    parameters.Add(consume(TokenType.LABEL, "Expected parameter name."));
                }
                while (match(TokenType.COMMA));
            }
            consume(TokenType.RIGHT_PAREN, "Expected ')' after parameters.");

            consume(TokenType.LEFT_BRACE, "Expected '{' before album body.");

            // parse the body inside a new scope containing the parameter names
            var body = new List<Statement>();
            scopes.Add(new HashSet<string>());
            try
            {
                foreach (Token param in parameters)
                {
                    declare(param);
                }

                while (!check(TokenType.RIGHT_BRACE) && !atEnd())
                {
                    var d = declaration();
                    if (d != null) body.Add(d);
                }
                consume(TokenType.RIGHT_BRACE, "Expected '}' after album body.");
            }
            finally
            {
                scopes.RemoveAt(scopes.Count - 1);
            }

            return new AlbumStatement(name, parameters, body);
        }



// -------- SCOPE MANAGEMENT --------

        //if variable is already declared in the current scope, report an error
        private void declare(Token name)
        {
            if (!scopes[^1].Add(name.Lexeme)) //innermost set, which is the last one in the list (global scope prioritized)
                Errors.ReportStaticError(name.Line, $"Already a variable named '{name.Lexeme}' in this scope.");
        }

    

        public Tree parse()
        {
            var statements = new List<Statement>();
            while (!atEnd())
            {
                Statement? stmt = declaration();
                if (stmt != null) statements.Add(stmt);
            }
            return new Tree(statements);
        }
    }
}