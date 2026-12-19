using System.Text.RegularExpressions;

namespace Rynix;

/// <summary>
/// Regex-based scanner for Rynix. One master regex made of named alternatives is run over
/// the whole source; the loop below runs once per TOKEN, not once per character.
/// Order of the rules matters: the first alternative that matches at a position wins.
/// </summary>
public sealed class Scanner
{
    private static readonly Dictionary<string, TokenType> Keywords = new()
    {
        ["var"] = TokenType.Var,       ["val"] = TokenType.Val,
        ["fun"] = TokenType.Fun,       ["class"] = TokenType.Class,
        ["if"] = TokenType.If,         ["else"] = TokenType.Else,
        ["while"] = TokenType.While,   ["for"] = TokenType.For,
        ["in"] = TokenType.In,         ["return"] = TokenType.Return,
        ["true"] = TokenType.True,     ["false"] = TokenType.False,
        ["null"] = TokenType.Null,     ["new"] = TokenType.New,
        ["print"] = TokenType.Print,   ["input"] = TokenType.Input,
        ["break"] = TokenType.Break,   ["continue"] = TokenType.Continue,
        ["init"] = TokenType.Init,

        ["Int"] = TokenType.IntType,   ["Float"] = TokenType.FloatType,
        ["String"] = TokenType.StringType, ["Bool"] = TokenType.BoolType,
        ["Char"] = TokenType.CharType, ["Array"] = TokenType.ArrayType,
        ["Void"] = TokenType.VoidType,
    };

    // The group name in the master regex is the TokenType name.
    private static readonly (TokenType Type, string Pattern)[] Rules =
    {
        // --- skipped ---
        (TokenType.Whitespace,          @"\s+"),
        (TokenType.LineComment,         @"//[^\r\n]*"),
        (TokenType.BlockComment,        @"/\*[\s\S]*?\*/"),
        (TokenType.UnterminatedComment, @"/\*[\s\S]*"),

        // --- strings and chars (error variants come right after the valid ones) ---
        (TokenType.StringLiteral,       @"""(?:[^""\\\r\n]|\\.)*"""),
        (TokenType.UnterminatedString,  @"""(?:[^""\\\r\n]|\\.)*"),
        (TokenType.CharLiteral,         @"'(?:[^'\\\r\n]|\\.)'"),
        (TokenType.InvalidChar,         @"'(?:[^'\\\r\n]|\\.)*'?"),

        // --- numbers (1user is an error; float before int; "1..10" => Int DotDot Int) ---
        (TokenType.InvalidIdentifier,   @"[0-9]+[A-Za-z_][A-Za-z0-9_]*"),
        (TokenType.FloatLiteral,        @"[0-9]+\.[0-9]+"),
        (TokenType.IntLiteral,          @"[0-9]+"),

        // --- identifiers (keywords and type names are resolved by dictionary lookup) ---
        (TokenType.Identifier,          @"[A-Za-z_][A-Za-z0-9_]*"),

        // --- operators (two-character ones first) ---
        (TokenType.EqualEqual,          @"=="),
        (TokenType.NotEqual,            @"!="),
        (TokenType.LessEqual,           @"<="),
        (TokenType.GreaterEqual,        @">="),
        (TokenType.Assign,              @"="),
        (TokenType.Less,                @"<"),
        (TokenType.Greater,             @">"),
        (TokenType.Plus,                @"\+"),
        (TokenType.Minus,               @"-"),
        (TokenType.Star,                @"\*"),
        (TokenType.Slash,               @"/"),
        (TokenType.Percent,             @"%"),

        // --- delimiters ---
        (TokenType.DotDot,              @"\.\."),
        (TokenType.Dot,                 @"\."),
        (TokenType.LParen,              @"\("),
        (TokenType.RParen,              @"\)"),
        (TokenType.LBrace,              @"\{"),
        (TokenType.RBrace,              @"\}"),
        (TokenType.LBracket,            @"\["),
        (TokenType.RBracket,            @"\]"),
        (TokenType.Comma,               @","),
        (TokenType.Colon,               @":"),

        // --- anything else ---
        (TokenType.Unknown,             @"[\s\S]"),
    };

    private static readonly HashSet<TokenType> Skipped = new()
    {
        TokenType.Whitespace, TokenType.LineComment, TokenType.BlockComment
    };

    private static readonly Dictionary<TokenType, Func<string, string>> ErrorMessages = new()
    {
        [TokenType.InvalidIdentifier]   = t => $"Invalid identifier '{t}': an identifier cannot start with a digit",
        [TokenType.InvalidChar]         = t => $"Invalid character literal {t}: a Char holds exactly one character in single quotes",
        [TokenType.UnterminatedString]  = t => $"Unterminated string literal {t}",
        [TokenType.UnterminatedComment] = _ => "Unterminated multi-line comment (missing */)",
        [TokenType.Unknown]             = t => $"Unexpected character '{t}'",
    };

    private static readonly Regex MasterRegex = new(
        string.Join("|", Rules.Select(r => $"(?<{r.Type}>{r.Pattern})")),
        RegexOptions.Compiled | RegexOptions.ExplicitCapture);

    private static readonly Regex NewLine = new(@"\n", RegexOptions.Compiled);

    public ScanResult Scan(string source)
    {
        // Offsets where each line starts (found with a regex, no manual char loop).
        int[] lineStarts = new[] { 0 }
            .Concat(NewLine.Matches(source).Select(m => m.Index + 1))
            .ToArray();

        var tokens = new List<Token>();
        var errors = new List<LexicalError>();

        foreach (Match m in MasterRegex.Matches(source))
        {
            // ExplicitCapture => only named groups exist; Groups[0] is the whole match.
            var type = Enum.Parse<TokenType>(m.Groups.Cast<Group>().Skip(1).First(g => g.Success).Name);

            if (Skipped.Contains(type)) continue;

            var (line, col) = Locate(lineStarts, m.Index);

            if (ErrorMessages.TryGetValue(type, out var message))
            {
                errors.Add(new LexicalError(message(m.Value), line, col, m.Value));
                continue;
            }

            if (type == TokenType.Identifier && Keywords.TryGetValue(m.Value, out var keyword))
                type = keyword;

            tokens.Add(new Token(type, m.Value, line, col));
        }

        var (eofLine, eofCol) = Locate(lineStarts, source.Length);
        tokens.Add(new Token(TokenType.EOF, "", eofLine, eofCol));

        return new ScanResult(tokens, errors);
    }

    private static (int Line, int Column) Locate(int[] lineStarts, int index)
    {
        int i = Array.BinarySearch(lineStarts, index);
        if (i < 0) i = ~i - 1;
        return (i + 1, index - lineStarts[i] + 1);
    }
}
