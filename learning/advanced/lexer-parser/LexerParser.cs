using System;
using System.Collections.Generic;
using System.Linq;

public enum TokenType { NUMBER, PLUS, MINUS, MULTIPLY, DIVIDE, LPAREN, RPAREN, EOF }

public class Token
{
    public TokenType Type;
    public string Value;
    public Token(TokenType type, string value = "") { Type = type; Value = value; }
    public override string ToString() => $"Token({Type}, {Value})";
}

public class Lexer
{
    private string text;
    private int pos = 0;

    public Lexer(string text) => this.text = text;

    public List<Token> Tokenize()
    {
        var tokens = new List<Token>();
        while (pos < text.Length)
        {
            char c = text[pos];
            if (char.IsWhiteSpace(c)) { pos++; continue; }
            if (char.IsDigit(c)) { tokens.Add(ReadNumber()); continue; }
            
            tokens.Add(c switch
            {
                '+' => new Token(TokenType.PLUS, "+"),
                '-' => new Token(TokenType.MINUS, "-"),
                '*' => new Token(TokenType.MULTIPLY, "*"),
                '/' => new Token(TokenType.DIVIDE, "/"),
                '(' => new Token(TokenType.LPAREN, "("),
                ')' => new Token(TokenType.RPAREN, ")"),
                _ => throw new Exception($"Unknown character: {c}")
            });
            pos++;
        }
        tokens.Add(new Token(TokenType.EOF));
        return tokens;
    }

    private Token ReadNumber()
    {
        int start = pos;
        while (pos < text.Length && char.IsDigit(text[pos])) pos++;
        return new Token(TokenType.NUMBER, text.Substring(start, pos - start));
    }
}

public class Parser
{
    private List<Token> tokens;
    private int pos = 0;

    public Parser(List<Token> tokens) => this.tokens = tokens;

    private Token Current => tokens[pos];
    private void Consume() => pos++;

    public int Parse() => ParseExpression();

    private int ParseExpression()
    {
        int result = ParseTerm();
        while (Current.Type == TokenType.PLUS || Current.Type == TokenType.MINUS)
        {
            var op = Current.Type;
            Consume();
            result = op == TokenType.PLUS ? result + ParseTerm() : result - ParseTerm();
        }
        return result;
    }

    private int ParseTerm()
    {
        int result = ParseFactor();
        while (Current.Type == TokenType.MULTIPLY || Current.Type == TokenType.DIVIDE)
        {
            var op = Current.Type;
            Consume();
            result = op == TokenType.MULTIPLY ? result * ParseFactor() : result / ParseFactor();
        }
        return result;
    }

    private int ParseFactor()
    {
        if (Current.Type == TokenType.NUMBER)
        {
            int value = int.Parse(Current.Value);
            Consume();
            return value;
        }
        if (Current.Type == TokenType.LPAREN)
        {
            Consume();
            int result = ParseExpression();
            Consume(); // RPAREN
            return result;
        }
        throw new Exception("Unexpected token");
    }
}

class Program
{
    static void Main()
    {
        Console.WriteLine("=== Expression Lexer & Parser ===\n");
        
        string[] expressions = {
            "2 + 3 * 4",
            "(2 + 3) * 4",
            "10 - 2 * 3",
            "100 / 5 + 3"
        };

        foreach (var expr in expressions)
        {
            var lexer = new Lexer(expr);
            var tokens = lexer.Tokenize();
            var parser = new Parser(tokens);
            int result = parser.Parse();
            Console.WriteLine($"{expr} = {result}");
        }
    }
}

/*
COMPILE & RUN:
--------------
csc LexerParser.cs
./LexerParser.exe
*/
