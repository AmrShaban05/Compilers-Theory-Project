using System.Collections.Generic;

namespace Rynix
{
    // Recursive Descent Parser for Rynix.
    // One procedure per non-terminal (same names as the CFG), one look-ahead token (Cur).
    public class Parser
    {
        readonly List<Token> _tokens;
        int _pos = 0;
        int _lastErrorPos = -1;
        public List<string> Errors = new List<string>();

        public Parser(List<Token> tokens)
        {
            _tokens = tokens;
        }

        // ---------- helpers ----------

        Token Cur { get { return _tokens[_pos]; } }

        bool Is(TokenType t) { return Cur.Type == t; }

        void Advance()
        {
            if (_pos < _tokens.Count - 1) _pos++;   // EOF is never consumed
        }

        ParseNode Eps() { return new ParseNode("ε"); }

        // report one error per token position (avoids cascading messages)
        void Error(string msg)
        {
            if (_pos == _lastErrorPos) return;
            _lastErrorPos = _pos;
            string found = Is(TokenType.EOF) ? "end of file" : "'" + Cur.Lexeme + "'";
            Errors.Add("Line " + Cur.Line + ": Syntax Error: " + msg + ", found " + found);
        }

        // ---------- token text helpers (built on the scanner's Token / TokenType) ----------

        // Text shown in the parse tree for a matched terminal.
        // Identifiers and literals show their kind + lexeme; keywords/operators show the lexeme itself.
        static string Display(Token t)
        {
            switch (t.Type)
            {
                case TokenType.Identifier:
                case TokenType.IntLiteral:
                case TokenType.FloatLiteral:
                case TokenType.StringLiteral:
                case TokenType.CharLiteral:
                    return t.Type + ": " + t.Lexeme;
                default:
                    return t.Lexeme;
            }
        }

        // Friendly name of a token type, used in "expected ..." error messages.
        static readonly Dictionary<TokenType, string> Names = new Dictionary<TokenType, string>
        {
            { TokenType.Var, "var" }, { TokenType.Val, "val" }, { TokenType.Fun, "fun" },
            { TokenType.Class, "class" }, { TokenType.If, "if" }, { TokenType.Else, "else" },
            { TokenType.While, "while" }, { TokenType.For, "for" }, { TokenType.In, "in" },
            { TokenType.Return, "return" }, { TokenType.True, "true" }, { TokenType.False, "false" },
            { TokenType.Null, "null" }, { TokenType.New, "new" }, { TokenType.Print, "print" },
            { TokenType.Input, "input" }, { TokenType.Break, "break" }, { TokenType.Continue, "continue" },
            { TokenType.Init, "init" },
            { TokenType.IntType, "Int" }, { TokenType.FloatType, "Float" }, { TokenType.StringType, "String" },
            { TokenType.BoolType, "Bool" }, { TokenType.CharType, "Char" }, { TokenType.ArrayType, "Array" },
            { TokenType.VoidType, "Void" },
            { TokenType.Identifier, "identifier" }, { TokenType.IntLiteral, "integer literal" },
            { TokenType.FloatLiteral, "float literal" }, { TokenType.StringLiteral, "string literal" },
            { TokenType.CharLiteral, "char literal" },
            { TokenType.Plus, "+" }, { TokenType.Minus, "-" }, { TokenType.Star, "*" },
            { TokenType.Slash, "/" }, { TokenType.Percent, "%" }, { TokenType.Assign, "=" },
            { TokenType.EqualEqual, "==" }, { TokenType.NotEqual, "!=" }, { TokenType.Less, "<" },
            { TokenType.LessEqual, "<=" }, { TokenType.Greater, ">" }, { TokenType.GreaterEqual, ">=" },
            { TokenType.LParen, "(" }, { TokenType.RParen, ")" }, { TokenType.LBrace, "{" },
            { TokenType.RBrace, "}" }, { TokenType.LBracket, "[" }, { TokenType.RBracket, "]" },
            { TokenType.Comma, "," }, { TokenType.Colon, ":" }, { TokenType.Dot, "." },
            { TokenType.DotDot, ".." }, { TokenType.EOF, "end of file" },
        };

        static string Describe(TokenType t)
        {
            string text;
            return Names.TryGetValue(t, out text) ? text : t.ToString();
        }

        // match(expectedToken): accept + advance if equal, otherwise error
        void Match(ParseNode parent, TokenType expected)
        {
            if (Cur.Type == expected)
            {
                parent.Add(new ParseNode(Display(Cur)));
                Advance();
            }
            else
                Error("expected '" + Describe(expected) + "'");
        }

        static bool StartsStatement(TokenType t)
        {
            switch (t)
            {
                case TokenType.Var: case TokenType.Val: case TokenType.If: case TokenType.While:
                case TokenType.For: case TokenType.Return: case TokenType.Break:
                case TokenType.Continue: case TokenType.Print: case TokenType.Identifier:
                    return true;
            }
            return false;
        }

        static bool StartsItem(TokenType t)
        {
            return t == TokenType.Fun || t == TokenType.Class || StartsStatement(t);
        }

        static bool StartsClassMember(TokenType t)
        {
            return t == TokenType.Var || t == TokenType.Fun || t == TokenType.Init;
        }

        static bool StartsExpression(TokenType t)
        {
            switch (t)
            {
                case TokenType.IntLiteral: case TokenType.FloatLiteral: case TokenType.StringLiteral:
                case TokenType.CharLiteral: case TokenType.True: case TokenType.False:
                case TokenType.Null: case TokenType.Minus: case TokenType.LParen:
                case TokenType.LBracket: case TokenType.New: case TokenType.Input:
                case TokenType.Identifier:
                    return true;
            }
            return false;
        }

        // ---------- entry point ----------

        public ParseNode Parse()
        {
            _pos = 0;
            _lastErrorPos = -1;
            Errors.Clear();
            return Program();
        }

        // ---------- program structure ----------

        // Program → Items
        ParseNode Program()
        {
            var n = new ParseNode("Program");
            n.Add(Items());
            return n;
        }

        // Items → Item Items | ε
        ParseNode Items()
        {
            var n = new ParseNode("Items");
            while (!Is(TokenType.EOF) && !StartsItem(Cur.Type))     // panic mode: skip bad token
            {
                Error("unexpected token");
                Advance();
            }
            if (Is(TokenType.EOF)) n.Add(Eps());
            else
            {
                n.Add(Item());
                n.Add(Items());
            }
            return n;
        }

        // Item → FunDecl | ClassDecl | Statement
        ParseNode Item()
        {
            var n = new ParseNode("Item");
            switch (Cur.Type)
            {
                case TokenType.Fun: n.Add(FunDecl()); break;
                case TokenType.Class: n.Add(ClassDecl()); break;
                default: n.Add(Statement()); break;
            }
            return n;
        }

        // FunDecl → fun identifier ( ParamList ) : RetType Block
        ParseNode FunDecl()
        {
            var n = new ParseNode("FunDecl");
            Match(n, TokenType.Fun);
            Match(n, TokenType.Identifier);
            Match(n, TokenType.LParen);
            n.Add(ParamList());
            Match(n, TokenType.RParen);
            Match(n, TokenType.Colon);
            n.Add(RetType());
            n.Add(Block());
            return n;
        }

        // RetType → Type | Void
        ParseNode RetType()
        {
            var n = new ParseNode("RetType");
            if (Is(TokenType.VoidType)) Match(n, TokenType.VoidType);
            else n.Add(Type());
            return n;
        }

        // ParamList → Params | ε
        ParseNode ParamList()
        {
            var n = new ParseNode("ParamList");
            if (Is(TokenType.Identifier)) n.Add(Params());
            else n.Add(Eps());
            return n;
        }

        // Params → Param ParTail
        ParseNode Params()
        {
            var n = new ParseNode("Params");
            n.Add(Param());
            n.Add(ParTail());
            return n;
        }

        // ParTail → , Param ParTail | ε
        ParseNode ParTail()
        {
            var n = new ParseNode("ParTail");
            if (Is(TokenType.Comma))
            {
                Match(n, TokenType.Comma);
                n.Add(Param());
                n.Add(ParTail());
            }
            else n.Add(Eps());
            return n;
        }

        // Param → identifier : Type
        ParseNode Param()
        {
            var n = new ParseNode("Param");
            Match(n, TokenType.Identifier);
            Match(n, TokenType.Colon);
            n.Add(Type());
            return n;
        }

        // Type → Int | Float | String | Bool | Char | Array < Type > | identifier
        ParseNode Type()
        {
            var n = new ParseNode("Type");
            switch (Cur.Type)
            {
                case TokenType.IntType: case TokenType.FloatType: case TokenType.StringType:
                case TokenType.BoolType: case TokenType.CharType: case TokenType.Identifier:
                    Match(n, Cur.Type);
                    break;
                case TokenType.ArrayType:
                    Match(n, TokenType.ArrayType);
                    Match(n, TokenType.Less);
                    n.Add(Type());
                    Match(n, TokenType.Greater);
                    break;
                default:
                    Error("expected a type");
                    break;
            }
            return n;
        }

        // Block → { Statements }
        ParseNode Block()
        {
            var n = new ParseNode("Block");
            Match(n, TokenType.LBrace);
            n.Add(Statements());
            Match(n, TokenType.RBrace);
            return n;
        }

        // Statements → Statement Statements | ε
        ParseNode Statements()
        {
            var n = new ParseNode("Statements");
            while (!Is(TokenType.RBrace) && !Is(TokenType.EOF) && !StartsStatement(Cur.Type))
            {
                Error("unexpected token");
                Advance();
            }
            if (StartsStatement(Cur.Type))
            {
                n.Add(Statement());
                n.Add(Statements());
            }
            else n.Add(Eps());
            return n;
        }

        // ---------- statements ----------

        // Statement → VarDecl | ValDecl | IfStmt | WhileStmt | ForStmt | ReturnStmt
        //           | BreakStmt | ContinueStmt | PrintStmt | identifier StmtTail
        ParseNode Statement()
        {
            var n = new ParseNode("Statement");
            switch (Cur.Type)
            {
                case TokenType.Var: n.Add(VarDecl()); break;
                case TokenType.Val: n.Add(ValDecl()); break;
                case TokenType.If: n.Add(IfStmt()); break;
                case TokenType.While: n.Add(WhileStmt()); break;
                case TokenType.For: n.Add(ForStmt()); break;
                case TokenType.Return: n.Add(ReturnStmt()); break;
                case TokenType.Break: n.Add(BreakStmt()); break;
                case TokenType.Continue: n.Add(ContinueStmt()); break;
                case TokenType.Print: n.Add(PrintStmt()); break;
                case TokenType.Identifier:
                    Match(n, TokenType.Identifier);
                    n.Add(StmtTail());
                    break;
            }
            return n;
        }

        // StmtTail → = Expression | [ Expression ] = Expression
        //          | ( ExprList ) | . identifier MemberTail
        ParseNode StmtTail()
        {
            var n = new ParseNode("StmtTail");
            switch (Cur.Type)
            {
                case TokenType.Assign:
                    Match(n, TokenType.Assign);
                    n.Add(Expression());
                    break;
                case TokenType.LBracket:
                    Match(n, TokenType.LBracket);
                    n.Add(Expression());
                    Match(n, TokenType.RBracket);
                    Match(n, TokenType.Assign);
                    n.Add(Expression());
                    break;
                case TokenType.LParen:
                    Match(n, TokenType.LParen);
                    n.Add(ExprList());
                    Match(n, TokenType.RParen);
                    break;
                case TokenType.Dot:
                    Match(n, TokenType.Dot);
                    Match(n, TokenType.Identifier);
                    n.Add(MemberTail());
                    break;
                default:
                    Error("expected '=', '[', '(' or '.' after identifier");
                    break;
            }
            return n;
        }

        // MemberTail → = Expression | ( ExprList )
        ParseNode MemberTail()
        {
            var n = new ParseNode("MemberTail");
            if (Is(TokenType.Assign))
            {
                Match(n, TokenType.Assign);
                n.Add(Expression());
            }
            else if (Is(TokenType.LParen))
            {
                Match(n, TokenType.LParen);
                n.Add(ExprList());
                Match(n, TokenType.RParen);
            }
            else Error("expected '=' or '(' after member name");
            return n;
        }

        // VarDecl → var identifier VarTail
        ParseNode VarDecl()
        {
            var n = new ParseNode("VarDecl");
            Match(n, TokenType.Var);
            Match(n, TokenType.Identifier);
            n.Add(VarTail());
            return n;
        }

        // VarTail → : Type VarInit | = Expression
        ParseNode VarTail()
        {
            var n = new ParseNode("VarTail");
            if (Is(TokenType.Colon))
            {
                Match(n, TokenType.Colon);
                n.Add(Type());
                n.Add(VarInit());
            }
            else if (Is(TokenType.Assign))
            {
                Match(n, TokenType.Assign);
                n.Add(Expression());
            }
            else Error("expected ':' or '=' after variable name");
            return n;
        }

        // VarInit → = Expression | ε
        ParseNode VarInit()
        {
            var n = new ParseNode("VarInit");
            if (Is(TokenType.Assign))
            {
                Match(n, TokenType.Assign);
                n.Add(Expression());
            }
            else n.Add(Eps());
            return n;
        }

        // ValDecl → val identifier : Type = Expression
        ParseNode ValDecl()
        {
            var n = new ParseNode("ValDecl");
            Match(n, TokenType.Val);
            Match(n, TokenType.Identifier);
            Match(n, TokenType.Colon);
            n.Add(Type());
            Match(n, TokenType.Assign);
            n.Add(Expression());
            return n;
        }

        // IfStmt → if Condition Block ElseClause
        ParseNode IfStmt()
        {
            var n = new ParseNode("IfStmt");
            Match(n, TokenType.If);
            n.Add(Condition());
            n.Add(Block());
            n.Add(ElseClause());
            return n;
        }

        // ElseClause → else Block | ε
        ParseNode ElseClause()
        {
            var n = new ParseNode("ElseClause");
            if (Is(TokenType.Else))
            {
                Match(n, TokenType.Else);
                n.Add(Block());
            }
            else n.Add(Eps());
            return n;
        }

        // WhileStmt → while Condition Block
        ParseNode WhileStmt()
        {
            var n = new ParseNode("WhileStmt");
            Match(n, TokenType.While);
            n.Add(Condition());
            n.Add(Block());
            return n;
        }

        // ForStmt → for identifier in Expression RangeTail Block
        ParseNode ForStmt()
        {
            var n = new ParseNode("ForStmt");
            Match(n, TokenType.For);
            Match(n, TokenType.Identifier);
            Match(n, TokenType.In);
            n.Add(Expression());
            n.Add(RangeTail());
            n.Add(Block());
            return n;
        }

        // RangeTail → .. Expression | ε
        ParseNode RangeTail()
        {
            var n = new ParseNode("RangeTail");
            if (Is(TokenType.DotDot))
            {
                Match(n, TokenType.DotDot);
                n.Add(Expression());
            }
            else n.Add(Eps());
            return n;
        }

        // ReturnStmt → return Expression
        ParseNode ReturnStmt()
        {
            var n = new ParseNode("ReturnStmt");
            Match(n, TokenType.Return);
            n.Add(Expression());
            return n;
        }

        // BreakStmt → break
        ParseNode BreakStmt()
        {
            var n = new ParseNode("BreakStmt");
            Match(n, TokenType.Break);
            return n;
        }

        // ContinueStmt → continue
        ParseNode ContinueStmt()
        {
            var n = new ParseNode("ContinueStmt");
            Match(n, TokenType.Continue);
            return n;
        }

        // PrintStmt → print ( Expression )
        ParseNode PrintStmt()
        {
            var n = new ParseNode("PrintStmt");
            Match(n, TokenType.Print);
            Match(n, TokenType.LParen);
            n.Add(Expression());
            Match(n, TokenType.RParen);
            return n;
        }

        // ---------- conditions and expressions ----------

        // Condition → Expression CondTail
        ParseNode Condition()
        {
            var n = new ParseNode("Condition");
            n.Add(Expression());
            n.Add(CondTail());
            return n;
        }

        // CondTail → RelOp Expression | ε
        ParseNode CondTail()
        {
            var n = new ParseNode("CondTail");
            switch (Cur.Type)
            {
                case TokenType.EqualEqual: case TokenType.NotEqual: case TokenType.Less:
                case TokenType.Greater: case TokenType.LessEqual: case TokenType.GreaterEqual:
                    n.Add(RelOp());
                    n.Add(Expression());
                    break;
                default:
                    n.Add(Eps());
                    break;
            }
            return n;
        }

        // Expression → Term Exp
        ParseNode Expression()
        {
            var n = new ParseNode("Expression");
            n.Add(Term());
            n.Add(Exp());
            return n;
        }

        // Exp → AddOp Term Exp | ε
        ParseNode Exp()
        {
            var n = new ParseNode("Exp");
            if (Is(TokenType.Plus) || Is(TokenType.Minus))
            {
                n.Add(AddOp());
                n.Add(Term());
                n.Add(Exp());
            }
            else n.Add(Eps());
            return n;
        }

        // Term → Factor Ter
        ParseNode Term()
        {
            var n = new ParseNode("Term");
            n.Add(Factor());
            n.Add(Ter());
            return n;
        }

        // Ter → MultOp Factor Ter | ε
        ParseNode Ter()
        {
            var n = new ParseNode("Ter");
            if (Is(TokenType.Star) || Is(TokenType.Slash) || Is(TokenType.Percent))
            {
                n.Add(MultOp());
                n.Add(Factor());
                n.Add(Ter());
            }
            else n.Add(Eps());
            return n;
        }

        // Factor → intLiteral | floatLiteral | stringLiteral | charLiteral | true | false | null
        //        | - Factor | ( Expression ) | [ ExprList ] | new identifier ( ExprList )
        //        | input ( ) | identifier FactorTail
        ParseNode Factor()
        {
            var n = new ParseNode("Factor");
            switch (Cur.Type)
            {
                case TokenType.IntLiteral: case TokenType.FloatLiteral:
                case TokenType.StringLiteral: case TokenType.CharLiteral:
                case TokenType.True: case TokenType.False: case TokenType.Null:
                    Match(n, Cur.Type);
                    break;
                case TokenType.Minus:
                    Match(n, TokenType.Minus);
                    n.Add(Factor());
                    break;
                case TokenType.LParen:
                    Match(n, TokenType.LParen);
                    n.Add(Expression());
                    Match(n, TokenType.RParen);
                    break;
                case TokenType.LBracket:
                    Match(n, TokenType.LBracket);
                    n.Add(ExprList());
                    Match(n, TokenType.RBracket);
                    break;
                case TokenType.New:
                    Match(n, TokenType.New);
                    Match(n, TokenType.Identifier);
                    Match(n, TokenType.LParen);
                    n.Add(ExprList());
                    Match(n, TokenType.RParen);
                    break;
                case TokenType.Input:
                    Match(n, TokenType.Input);
                    Match(n, TokenType.LParen);
                    Match(n, TokenType.RParen);
                    break;
                case TokenType.Identifier:
                    Match(n, TokenType.Identifier);
                    n.Add(FactorTail());
                    break;
                default:
                    Error("expected an expression");
                    break;
            }
            return n;
        }

        // FactorTail → [ Expression ] | ( ExprList ) | . identifier CallTail | ε
        ParseNode FactorTail()
        {
            var n = new ParseNode("FactorTail");
            switch (Cur.Type)
            {
                case TokenType.LBracket:
                    Match(n, TokenType.LBracket);
                    n.Add(Expression());
                    Match(n, TokenType.RBracket);
                    break;
                case TokenType.LParen:
                    Match(n, TokenType.LParen);
                    n.Add(ExprList());
                    Match(n, TokenType.RParen);
                    break;
                case TokenType.Dot:
                    Match(n, TokenType.Dot);
                    Match(n, TokenType.Identifier);
                    n.Add(CallTail());
                    break;
                default:
                    n.Add(Eps());
                    break;
            }
            return n;
        }

        // CallTail → ( ExprList ) | ε
        ParseNode CallTail()
        {
            var n = new ParseNode("CallTail");
            if (Is(TokenType.LParen))
            {
                Match(n, TokenType.LParen);
                n.Add(ExprList());
                Match(n, TokenType.RParen);
            }
            else n.Add(Eps());
            return n;
        }

        // RelOp → == | != | < | > | <= | >=
        ParseNode RelOp()
        {
            var n = new ParseNode("RelOp");
            Match(n, Cur.Type);
            return n;
        }

        // AddOp → + | -
        ParseNode AddOp()
        {
            var n = new ParseNode("AddOp");
            Match(n, Cur.Type);
            return n;
        }

        // MultOp → * | / | %
        ParseNode MultOp()
        {
            var n = new ParseNode("MultOp");
            Match(n, Cur.Type);
            return n;
        }

        // ExprList → Exprs | ε
        ParseNode ExprList()
        {
            var n = new ParseNode("ExprList");
            if (StartsExpression(Cur.Type)) n.Add(Exprs());
            else n.Add(Eps());
            return n;
        }

        // Exprs → Expression ExprTail
        ParseNode Exprs()
        {
            var n = new ParseNode("Exprs");
            n.Add(Expression());
            n.Add(ExprTail());
            return n;
        }

        // ExprTail → , Expression ExprTail | ε
        ParseNode ExprTail()
        {
            var n = new ParseNode("ExprTail");
            if (Is(TokenType.Comma))
            {
                Match(n, TokenType.Comma);
                n.Add(Expression());
                n.Add(ExprTail());
            }
            else n.Add(Eps());
            return n;
        }

        // ---------- classes ----------

        // ClassDecl → class identifier { ClassMembers }
        ParseNode ClassDecl()
        {
            var n = new ParseNode("ClassDecl");
            Match(n, TokenType.Class);
            Match(n, TokenType.Identifier);
            Match(n, TokenType.LBrace);
            n.Add(ClassMembers());
            Match(n, TokenType.RBrace);
            return n;
        }

        // ClassMembers → ClassMember ClassMembers | ε
        ParseNode ClassMembers()
        {
            var n = new ParseNode("ClassMembers");
            while (!Is(TokenType.RBrace) && !Is(TokenType.EOF) && !StartsClassMember(Cur.Type))
            {
                Error("unexpected token in class body");
                Advance();
            }
            if (StartsClassMember(Cur.Type))
            {
                n.Add(ClassMember());
                n.Add(ClassMembers());
            }
            else n.Add(Eps());
            return n;
        }

        // ClassMember → VarDecl | FunDecl | Constructor
        ParseNode ClassMember()
        {
            var n = new ParseNode("ClassMember");
            switch (Cur.Type)
            {
                case TokenType.Var: n.Add(VarDecl()); break;
                case TokenType.Fun: n.Add(FunDecl()); break;
                case TokenType.Init: n.Add(Constructor()); break;
            }
            return n;
        }

        // Constructor → init ( ParamList ) Block
        ParseNode Constructor()
        {
            var n = new ParseNode("Constructor");
            Match(n, TokenType.Init);
            Match(n, TokenType.LParen);
            n.Add(ParamList());
            Match(n, TokenType.RParen);
            n.Add(Block());
            return n;
        }
    }
}
