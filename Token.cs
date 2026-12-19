namespace Rynix;

public enum TokenType
{
    // ---- Keywords (from the Rynix reserved words list, plus 'init' from section 22) ----
    Var, Val, Fun, Class, If, Else, While, For, In, Return,
    True, False, Null, New, Print, Input, Break, Continue, Init,

    // ---- Built-in type names ----
    IntType, FloatType, StringType, BoolType, CharType, ArrayType, VoidType,

    // ---- Names and literals ----
    Identifier,
    IntLiteral, FloatLiteral, StringLiteral, CharLiteral,

    // ---- Operators ----
    Plus, Minus, Star, Slash, Percent,                       // + - * / %
    Assign,                                                  // =
    EqualEqual, NotEqual, Less, LessEqual, Greater, GreaterEqual, // == != < <= > >=

    // ---- Delimiters ----
    LParen, RParen, LBrace, RBrace, LBracket, RBracket,      // ( ) { } [ ]
    Comma, Colon, Dot, DotDot,                               // , : . ..

    EOF,

    // ---- Internal: matched by the scanner but never reach the parser ----
    Whitespace, LineComment, BlockComment,
    InvalidIdentifier, InvalidChar, UnterminatedString, UnterminatedComment, Unknown
}

public sealed record Token(TokenType Type, string Lexeme, int Line, int Column)
{
    public override string ToString() => $"{Line,3}:{Column,-3} {Type,-14} {Lexeme}";
}

public sealed record LexicalError(string Message, int Line, int Column, string Text)
{
    public override string ToString() => $"Lexical error at {Line}:{Column}: {Message}";
}

public sealed record ScanResult(List<Token> Tokens, List<LexicalError> Errors)
{
    public bool HasErrors => Errors.Count > 0;
}
