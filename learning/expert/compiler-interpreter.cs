// Complete Interpreter for Simple Language with REPL
// Features: Variables, functions, control flow, lexer, parser, AST, symbol tables

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SimpleInterpreter
{
    // ===== TOKEN DEFINITIONS =====
    public enum TokenType
    {
        // Literals
        NUMBER, IDENTIFIER, STRING,
        
        // Keywords
        LET, FUNC, IF, ELSE, WHILE, RETURN, PRINT,
        
        // Operators
        PLUS, MINUS, MULTIPLY, DIVIDE, MODULO,
        ASSIGN, EQ, NEQ, LT, GT, LTE, GTE,
        AND, OR, NOT,
        
        // Delimiters
        LPAREN, RPAREN, LBRACE, RBRACE, COMMA, SEMICOLON,
        
        // Special
        EOF, NEWLINE
    }

    public class Token
    {
        public TokenType Type { get; set; }
        public string Value { get; set; }
        public int Line { get; set; }
        public int Column { get; set; }

        public Token(TokenType type, string value, int line, int column)
        {
            Type = type;
            Value = value;
            Line = line;
            Column = column;
        }

        public override string ToString() => $"Token({Type}, '{Value}', {Line}:{Column})";
    }

    // ===== LEXER =====
    public class Lexer
    {
        private readonly string _source;
        private int _position = 0;
        private int _line = 1;
        private int _column = 1;
        private readonly Dictionary<string, TokenType> _keywords;

        public Lexer(string source)
        {
            _source = source;
            _keywords = new Dictionary<string, TokenType>
            {
                {"let", TokenType.LET},
                {"func", TokenType.FUNC},
                {"if", TokenType.IF},
                {"else", TokenType.ELSE},
                {"while", TokenType.WHILE},
                {"return", TokenType.RETURN},
                {"print", TokenType.PRINT},
                {"and", TokenType.AND},
                {"or", TokenType.OR},
                {"not", TokenType.NOT}
            };
        }

        private char Current => _position < _source.Length ? _source[_position] : '\0';
        private char Peek(int offset = 1) => _position + offset < _source.Length ? _source[_position + offset] : '\0';

        private void Advance()
        {
            if (Current == '\n')
            {
                _line++;
                _column = 1;
            }
            else
            {
                _column++;
            }
            _position++;
        }

        private void SkipWhitespace()
        {
            while (char.IsWhiteSpace(Current) && Current != '\n')
                Advance();
        }

        private void SkipComment()
        {
            if (Current == '/' && Peek() == '/')
            {
                while (Current != '\n' && Current != '\0')
                    Advance();
            }
        }

        private Token Number()
        {
            int startColumn = _column;
            var sb = new StringBuilder();
            
            while (char.IsDigit(Current) || Current == '.')
            {
                sb.Append(Current);
                Advance();
            }
            
            return new Token(TokenType.NUMBER, sb.ToString(), _line, startColumn);
        }

        private Token Identifier()
        {
            int startColumn = _column;
            var sb = new StringBuilder();
            
            while (char.IsLetterOrDigit(Current) || Current == '_')
            {
                sb.Append(Current);
                Advance();
            }
            
            string value = sb.ToString();
            TokenType type = _keywords.ContainsKey(value) ? _keywords[value] : TokenType.IDENTIFIER;
            
            return new Token(type, value, _line, startColumn);
        }

        private Token String()
        {
            int startColumn = _column;
            Advance(); // Skip opening quote
            var sb = new StringBuilder();
            
            while (Current != '"' && Current != '\0')
            {
                if (Current == '\\' && Peek() == '"')
                {
                    Advance();
                    sb.Append('"');
                    Advance();
                }
                else
                {
                    sb.Append(Current);
                    Advance();
                }
            }
            
            if (Current == '"')
                Advance(); // Skip closing quote
            
            return new Token(TokenType.STRING, sb.ToString(), _line, startColumn);
        }

        public List<Token> Tokenize()
        {
            var tokens = new List<Token>();
            
            while (Current != '\0')
            {
                SkipWhitespace();
                SkipComment();
                
                if (Current == '\0') break;
                
                int startColumn = _column;
                
                if (Current == '\n')
                {
                    tokens.Add(new Token(TokenType.NEWLINE, "\n", _line, _column));
                    Advance();
                }
                else if (char.IsDigit(Current))
                {
                    tokens.Add(Number());
                }
                else if (char.IsLetter(Current) || Current == '_')
                {
                    tokens.Add(Identifier());
                }
                else if (Current == '"')
                {
                    tokens.Add(String());
                }
                else
                {
                    Token token = Current switch
                    {
                        '+' => new Token(TokenType.PLUS, "+", _line, startColumn),
                        '-' => new Token(TokenType.MINUS, "-", _line, startColumn),
                        '*' => new Token(TokenType.MULTIPLY, "*", _line, startColumn),
                        '/' => new Token(TokenType.DIVIDE, "/", _line, startColumn),
                        '%' => new Token(TokenType.MODULO, "%", _line, startColumn),
                        '(' => new Token(TokenType.LPAREN, "(", _line, startColumn),
                        ')' => new Token(TokenType.RPAREN, ")", _line, startColumn),
                        '{' => new Token(TokenType.LBRACE, "{", _line, startColumn),
                        '}' => new Token(TokenType.RBRACE, "}", _line, startColumn),
                        ',' => new Token(TokenType.COMMA, ",", _line, startColumn),
                        ';' => new Token(TokenType.SEMICOLON, ";", _line, startColumn),
                        '=' when Peek() == '=' => new Token(TokenType.EQ, "==", _line, startColumn),
                        '=' => new Token(TokenType.ASSIGN, "=", _line, startColumn),
                        '!' when Peek() == '=' => new Token(TokenType.NEQ, "!=", _line, startColumn),
                        '<' when Peek() == '=' => new Token(TokenType.LTE, "<=", _line, startColumn),
                        '<' => new Token(TokenType.LT, "<", _line, startColumn),
                        '>' when Peek() == '=' => new Token(TokenType.GTE, ">=", _line, startColumn),
                        '>' => new Token(TokenType.GT, ">", _line, startColumn),
                        _ => throw new Exception($"Unexpected character '{Current}' at {_line}:{startColumn}")
                    };
                    
                    Advance();
                    if (token.Value.Length == 2) Advance(); // For two-char operators
                    
                    tokens.Add(token);
                }
            }
            
            tokens.Add(new Token(TokenType.EOF, "", _line, _column));
            return tokens;
        }
    }

    // ===== AST NODES =====
    public abstract class ASTNode { }

    public class NumberNode : ASTNode
    {
        public double Value { get; set; }
        public NumberNode(double value) => Value = value;
        public override string ToString() => $"Number({Value})";
    }

    public class StringNode : ASTNode
    {
        public string Value { get; set; }
        public StringNode(string value) => Value = value;
        public override string ToString() => $"String(\"{Value}\")";
    }

    public class IdentifierNode : ASTNode
    {
        public string Name { get; set; }
        public IdentifierNode(string name) => Name = name;
        public override string ToString() => $"Identifier({Name})";
    }

    public class BinaryOpNode : ASTNode
    {
        public ASTNode Left { get; set; }
        public TokenType Operator { get; set; }
        public ASTNode Right { get; set; }
        
        public BinaryOpNode(ASTNode left, TokenType op, ASTNode right)
        {
            Left = left;
            Operator = op;
            Right = right;
        }
        
        public override string ToString() => $"BinaryOp({Left} {Operator} {Right})";
    }

    public class UnaryOpNode : ASTNode
    {
        public TokenType Operator { get; set; }
        public ASTNode Operand { get; set; }
        
        public UnaryOpNode(TokenType op, ASTNode operand)
        {
            Operator = op;
            Operand = operand;
        }
        
        public override string ToString() => $"UnaryOp({Operator} {Operand})";
    }

    public class AssignmentNode : ASTNode
    {
        public string Name { get; set; }
        public ASTNode Value { get; set; }
        
        public AssignmentNode(string name, ASTNode value)
        {
            Name = name;
            Value = value;
        }
        
        public override string ToString() => $"Assignment({Name} = {Value})";
    }

    public class IfNode : ASTNode
    {
        public ASTNode Condition { get; set; }
        public List<ASTNode> ThenBlock { get; set; }
        public List<ASTNode> ElseBlock { get; set; }
        
        public IfNode(ASTNode condition, List<ASTNode> thenBlock, List<ASTNode> elseBlock = null)
        {
            Condition = condition;
            ThenBlock = thenBlock;
            ElseBlock = elseBlock;
        }
    }

    public class WhileNode : ASTNode
    {
        public ASTNode Condition { get; set; }
        public List<ASTNode> Body { get; set; }
        
        public WhileNode(ASTNode condition, List<ASTNode> body)
        {
            Condition = condition;
            Body = body;
        }
    }

    public class FunctionDefNode : ASTNode
    {
        public string Name { get; set; }
        public List<string> Parameters { get; set; }
        public List<ASTNode> Body { get; set; }
        
        public FunctionDefNode(string name, List<string> parameters, List<ASTNode> body)
        {
            Name = name;
            Parameters = parameters;
            Body = body;
        }
    }

    public class FunctionCallNode : ASTNode
    {
        public string Name { get; set; }
        public List<ASTNode> Arguments { get; set; }
        
        public FunctionCallNode(string name, List<ASTNode> arguments)
        {
            Name = name;
            Arguments = arguments;
        }
        
        public override string ToString() => $"FunctionCall({Name})";
    }

    public class ReturnNode : ASTNode
    {
        public ASTNode Value { get; set; }
        public ReturnNode(ASTNode value) => Value = value;
    }

    public class PrintNode : ASTNode
    {
        public ASTNode Value { get; set; }
        public PrintNode(ASTNode value) => Value = value;
    }

    // ===== PARSER =====
    public class Parser
    {
        private readonly List<Token> _tokens;
        private int _position = 0;

        public Parser(List<Token> tokens)
        {
            _tokens = tokens.Where(t => t.Type != TokenType.NEWLINE).ToList();
        }

        private Token Current => _position < _tokens.Count ? _tokens[_position] : _tokens[^1];
        private Token Peek(int offset = 1) => _position + offset < _tokens.Count ? _tokens[_position + offset] : _tokens[^1];

        private Token Consume(TokenType expected)
        {
            if (Current.Type != expected)
                throw new Exception($"Expected {expected}, got {Current.Type} at {Current.Line}:{Current.Column}");
            return _tokens[_position++];
        }

        private bool Match(params TokenType[] types) => types.Contains(Current.Type);

        public List<ASTNode> Parse()
        {
            var statements = new List<ASTNode>();
            
            while (Current.Type != TokenType.EOF)
            {
                statements.Add(Statement());
            }
            
            return statements;
        }

        private ASTNode Statement()
        {
            if (Match(TokenType.LET))
            {
                _position++;
                string name = Consume(TokenType.IDENTIFIER).Value;
                Consume(TokenType.ASSIGN);
                ASTNode value = Expression();
                if (Match(TokenType.SEMICOLON)) _position++;
                return new AssignmentNode(name, value);
            }
            else if (Match(TokenType.FUNC))
            {
                return FunctionDefinition();
            }
            else if (Match(TokenType.IF))
            {
                return IfStatement();
            }
            else if (Match(TokenType.WHILE))
            {
                return WhileStatement();
            }
            else if (Match(TokenType.RETURN))
            {
                _position++;
                ASTNode value = Expression();
                if (Match(TokenType.SEMICOLON)) _position++;
                return new ReturnNode(value);
            }
            else if (Match(TokenType.PRINT))
            {
                _position++;
                ASTNode value = Expression();
                if (Match(TokenType.SEMICOLON)) _position++;
                return new PrintNode(value);
            }
            else if (Match(TokenType.IDENTIFIER) && Peek().Type == TokenType.ASSIGN)
            {
                string name = Consume(TokenType.IDENTIFIER).Value;
                Consume(TokenType.ASSIGN);
                ASTNode value = Expression();
                if (Match(TokenType.SEMICOLON)) _position++;
                return new AssignmentNode(name, value);
            }
            else
            {
                ASTNode expr = Expression();
                if (Match(TokenType.SEMICOLON)) _position++;
                return expr;
            }
        }

        private ASTNode FunctionDefinition()
        {
            Consume(TokenType.FUNC);
            string name = Consume(TokenType.IDENTIFIER).Value;
            Consume(TokenType.LPAREN);
            
            var parameters = new List<string>();
            while (!Match(TokenType.RPAREN))
            {
                parameters.Add(Consume(TokenType.IDENTIFIER).Value);
                if (Match(TokenType.COMMA)) _position++;
            }
            Consume(TokenType.RPAREN);
            
            Consume(TokenType.LBRACE);
            var body = new List<ASTNode>();
            while (!Match(TokenType.RBRACE))
            {
                body.Add(Statement());
            }
            Consume(TokenType.RBRACE);
            
            return new FunctionDefNode(name, parameters, body);
        }

        private ASTNode IfStatement()
        {
            Consume(TokenType.IF);
            Consume(TokenType.LPAREN);
            ASTNode condition = Expression();
            Consume(TokenType.RPAREN);
            
            Consume(TokenType.LBRACE);
            var thenBlock = new List<ASTNode>();
            while (!Match(TokenType.RBRACE))
            {
                thenBlock.Add(Statement());
            }
            Consume(TokenType.RBRACE);
            
            List<ASTNode> elseBlock = null;
            if (Match(TokenType.ELSE))
            {
                _position++;
                Consume(TokenType.LBRACE);
                elseBlock = new List<ASTNode>();
                while (!Match(TokenType.RBRACE))
                {
                    elseBlock.Add(Statement());
                }
                Consume(TokenType.RBRACE);
            }
            
            return new IfNode(condition, thenBlock, elseBlock);
        }

        private ASTNode WhileStatement()
        {
            Consume(TokenType.WHILE);
            Consume(TokenType.LPAREN);
            ASTNode condition = Expression();
            Consume(TokenType.RPAREN);
            
            Consume(TokenType.LBRACE);
            var body = new List<ASTNode>();
            while (!Match(TokenType.RBRACE))
            {
                body.Add(Statement());
            }
            Consume(TokenType.RBRACE);
            
            return new WhileNode(condition, body);
        }

        private ASTNode Expression() => OrExpression();

        private ASTNode OrExpression()
        {
            ASTNode node = AndExpression();
            
            while (Match(TokenType.OR))
            {
                TokenType op = Current.Type;
                _position++;
                node = new BinaryOpNode(node, op, AndExpression());
            }
            
            return node;
        }

        private ASTNode AndExpression()
        {
            ASTNode node = ComparisonExpression();
            
            while (Match(TokenType.AND))
            {
                TokenType op = Current.Type;
                _position++;
                node = new BinaryOpNode(node, op, ComparisonExpression());
            }
            
            return node;
        }

        private ASTNode ComparisonExpression()
        {
            ASTNode node = AdditiveExpression();
            
            while (Match(TokenType.EQ, TokenType.NEQ, TokenType.LT, TokenType.GT, TokenType.LTE, TokenType.GTE))
            {
                TokenType op = Current.Type;
                _position++;
                node = new BinaryOpNode(node, op, AdditiveExpression());
            }
            
            return node;
        }

        private ASTNode AdditiveExpression()
        {
            ASTNode node = MultiplicativeExpression();
            
            while (Match(TokenType.PLUS, TokenType.MINUS))
            {
                TokenType op = Current.Type;
                _position++;
                node = new BinaryOpNode(node, op, MultiplicativeExpression());
            }
            
            return node;
        }

        private ASTNode MultiplicativeExpression()
        {
            ASTNode node = UnaryExpression();
            
            while (Match(TokenType.MULTIPLY, TokenType.DIVIDE, TokenType.MODULO))
            {
                TokenType op = Current.Type;
                _position++;
                node = new BinaryOpNode(node, op, UnaryExpression());
            }
            
            return node;
        }

        private ASTNode UnaryExpression()
        {
            if (Match(TokenType.NOT, TokenType.MINUS))
            {
                TokenType op = Current.Type;
                _position++;
                return new UnaryOpNode(op, UnaryExpression());
            }
            
            return PrimaryExpression();
        }

        private ASTNode PrimaryExpression()
        {
            if (Match(TokenType.NUMBER))
            {
                double value = double.Parse(Consume(TokenType.NUMBER).Value);
                return new NumberNode(value);
            }
            else if (Match(TokenType.STRING))
            {
                string value = Consume(TokenType.STRING).Value;
                return new StringNode(value);
            }
            else if (Match(TokenType.IDENTIFIER))
            {
                string name = Consume(TokenType.IDENTIFIER).Value;
                
                if (Match(TokenType.LPAREN))
                {
                    _position++;
                    var arguments = new List<ASTNode>();
                    
                    while (!Match(TokenType.RPAREN))
                    {
                        arguments.Add(Expression());
                        if (Match(TokenType.COMMA)) _position++;
                    }
                    
                    Consume(TokenType.RPAREN);
                    return new FunctionCallNode(name, arguments);
                }
                
                return new IdentifierNode(name);
            }
            else if (Match(TokenType.LPAREN))
            {
                _position++;
                ASTNode node = Expression();
                Consume(TokenType.RPAREN);
                return node;
            }
            
            throw new Exception($"Unexpected token {Current.Type} at {Current.Line}:{Current.Column}");
        }
    }

    // ===== RUNTIME VALUES =====
    public abstract class RuntimeValue { }

    public class NumberValue : RuntimeValue
    {
        public double Value { get; set; }
        public NumberValue(double value) => Value = value;
        public override string ToString() => Value.ToString();
    }

    public class StringValue : RuntimeValue
    {
        public string Value { get; set; }
        public StringValue(string value) => Value = value;
        public override string ToString() => Value;
    }

    public class FunctionValue : RuntimeValue
    {
        public List<string> Parameters { get; set; }
        public List<ASTNode> Body { get; set; }
        public Environment ClosureEnv { get; set; }
        
        public FunctionValue(List<string> parameters, List<ASTNode> body, Environment closureEnv)
        {
            Parameters = parameters;
            Body = body;
            ClosureEnv = closureEnv;
        }
        
        public override string ToString() => $"<function>";
    }

    public class ReturnValue : RuntimeValue
    {
        public RuntimeValue Value { get; set; }
        public ReturnValue(RuntimeValue value) => Value = value;
    }

    // ===== ENVIRONMENT / SYMBOL TABLE =====
    public class Environment
    {
        private readonly Dictionary<string, RuntimeValue> _variables = new();
        private readonly Environment _parent;

        public Environment(Environment parent = null)
        {
            _parent = parent;
        }

        public void Define(string name, RuntimeValue value)
        {
            _variables[name] = value;
        }

        public RuntimeValue Get(string name)
        {
            if (_variables.ContainsKey(name))
                return _variables[name];
            
            if (_parent != null)
                return _parent.Get(name);
            
            throw new Exception($"Undefined variable: {name}");
        }

        public void Set(string name, RuntimeValue value)
        {
            if (_variables.ContainsKey(name))
            {
                _variables[name] = value;
                return;
            }
            
            if (_parent != null)
            {
                _parent.Set(name, value);
                return;
            }
            
            throw new Exception($"Undefined variable: {name}");
        }
    }

    // ===== INTERPRETER =====
    public class Interpreter
    {
        private Environment _globalEnv;

        public Interpreter()
        {
            _globalEnv = new Environment();
        }

        public RuntimeValue Evaluate(ASTNode node, Environment env)
        {
            switch (node)
            {
                case NumberNode n:
                    return new NumberValue(n.Value);
                
                case StringNode s:
                    return new StringValue(s.Value);
                
                case IdentifierNode i:
                    return env.Get(i.Name);
                
                case BinaryOpNode b:
                    return EvaluateBinaryOp(b, env);
                
                case UnaryOpNode u:
                    return EvaluateUnaryOp(u, env);
                
                case AssignmentNode a:
                    RuntimeValue value = Evaluate(a.Value, env);
                    try
                    {
                        env.Set(a.Name, value);
                    }
                    catch
                    {
                        env.Define(a.Name, value);
                    }
                    return value;
                
                case IfNode ifNode:
                    RuntimeValue condition = Evaluate(ifNode.Condition, env);
                    bool isTrue = IsTruthy(condition);
                    
                    if (isTrue)
                    {
                        foreach (var stmt in ifNode.ThenBlock)
                        {
                            RuntimeValue result = Evaluate(stmt, env);
                            if (result is ReturnValue) return result;
                        }
                    }
                    else if (ifNode.ElseBlock != null)
                    {
                        foreach (var stmt in ifNode.ElseBlock)
                        {
                            RuntimeValue result = Evaluate(stmt, env);
                            if (result is ReturnValue) return result;
                        }
                    }
                    return new NumberValue(0);
                
                case WhileNode w:
                    while (IsTruthy(Evaluate(w.Condition, env)))
                    {
                        foreach (var stmt in w.Body)
                        {
                            RuntimeValue result = Evaluate(stmt, env);
                            if (result is ReturnValue) return result;
                        }
                    }
                    return new NumberValue(0);
                
                case FunctionDefNode f:
                    var func = new FunctionValue(f.Parameters, f.Body, env);
                    env.Define(f.Name, func);
                    return func;
                
                case FunctionCallNode call:
                    RuntimeValue funcValue = env.Get(call.Name);
                    if (funcValue is not FunctionValue function)
                        throw new Exception($"{call.Name} is not a function");
                    
                    if (function.Parameters.Count != call.Arguments.Count)
                        throw new Exception($"Function {call.Name} expects {function.Parameters.Count} arguments, got {call.Arguments.Count}");
                    
                    var callEnv = new Environment(function.ClosureEnv);
                    for (int i = 0; i < function.Parameters.Count; i++)
                    {
                        RuntimeValue argValue = Evaluate(call.Arguments[i], env);
                        callEnv.Define(function.Parameters[i], argValue);
                    }
                    
                    RuntimeValue returnValue = new NumberValue(0);
                    foreach (var stmt in function.Body)
                    {
                        returnValue = Evaluate(stmt, callEnv);
                        if (returnValue is ReturnValue ret)
                            return ret.Value;
                    }
                    return returnValue;
                
                case ReturnNode r:
                    return new ReturnValue(Evaluate(r.Value, env));
                
                case PrintNode p:
                    RuntimeValue printValue = Evaluate(p.Value, env);
                    Console.WriteLine(printValue.ToString());
                    return printValue;
                
                default:
                    throw new Exception($"Unknown node type: {node.GetType().Name}");
            }
        }

        private RuntimeValue EvaluateBinaryOp(BinaryOpNode node, Environment env)
        {
            RuntimeValue left = Evaluate(node.Left, env);
            RuntimeValue right = Evaluate(node.Right, env);

            if (left is NumberValue l && right is NumberValue r)
            {
                return node.Operator switch
                {
                    TokenType.PLUS => new NumberValue(l.Value + r.Value),
                    TokenType.MINUS => new NumberValue(l.Value - r.Value),
                    TokenType.MULTIPLY => new NumberValue(l.Value * r.Value),
                    TokenType.DIVIDE => new NumberValue(l.Value / r.Value),
                    TokenType.MODULO => new NumberValue(l.Value % r.Value),
                    TokenType.EQ => new NumberValue(l.Value == r.Value ? 1 : 0),
                    TokenType.NEQ => new NumberValue(l.Value != r.Value ? 1 : 0),
                    TokenType.LT => new NumberValue(l.Value < r.Value ? 1 : 0),
                    TokenType.GT => new NumberValue(l.Value > r.Value ? 1 : 0),
                    TokenType.LTE => new NumberValue(l.Value <= r.Value ? 1 : 0),
                    TokenType.GTE => new NumberValue(l.Value >= r.Value ? 1 : 0),
                    _ => throw new Exception($"Unknown operator: {node.Operator}")
                };
            }

            if (left is StringValue ls && right is StringValue rs && node.Operator == TokenType.PLUS)
            {
                return new StringValue(ls.Value + rs.Value);
            }

            if (node.Operator == TokenType.AND)
            {
                return new NumberValue(IsTruthy(left) && IsTruthy(right) ? 1 : 0);
            }

            if (node.Operator == TokenType.OR)
            {
                return new NumberValue(IsTruthy(left) || IsTruthy(right) ? 1 : 0);
            }

            throw new Exception($"Type error in binary operation");
        }

        private RuntimeValue EvaluateUnaryOp(UnaryOpNode node, Environment env)
        {
            RuntimeValue operand = Evaluate(node.Operand, env);

            return node.Operator switch
            {
                TokenType.MINUS when operand is NumberValue n => new NumberValue(-n.Value),
                TokenType.NOT => new NumberValue(IsTruthy(operand) ? 0 : 1),
                _ => throw new Exception($"Unknown unary operator: {node.Operator}")
            };
        }

        private bool IsTruthy(RuntimeValue value)
        {
            if (value is NumberValue n)
                return n.Value != 0;
            if (value is StringValue s)
                return s.Value.Length > 0;
            return false;
        }

        public void Execute(string source)
        {
            try
            {
                var lexer = new Lexer(source);
                var tokens = lexer.Tokenize();
                
                var parser = new Parser(tokens);
                var ast = parser.Parse();
                
                foreach (var node in ast)
                {
                    Evaluate(node, _globalEnv);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
        }

        public RuntimeValue ExecuteExpression(string source)
        {
            var lexer = new Lexer(source);
            var tokens = lexer.Tokenize();
            var parser = new Parser(tokens);
            var ast = parser.Parse();
            
            RuntimeValue result = new NumberValue(0);
            foreach (var node in ast)
            {
                result = Evaluate(node, _globalEnv);
            }
            return result;
        }
    }

    // ===== REPL =====
    public class REPL
    {
        private readonly Interpreter _interpreter;

        public REPL()
        {
            _interpreter = new Interpreter();
        }

        public void Run()
        {
            Console.WriteLine("=== Simple Language Interpreter ===");
            Console.WriteLine("Type 'exit' to quit, 'help' for examples");
            Console.WriteLine();

            while (true)
            {
                Console.Write(">>> ");
                string input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input))
                    continue;

                if (input.Trim() == "exit")
                    break;

                if (input.Trim() == "help")
                {
                    ShowHelp();
                    continue;
                }

                try
                {
                    var result = _interpreter.ExecuteExpression(input);
                    if (!(result is ReturnValue))
                        Console.WriteLine($"=> {result}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error: {ex.Message}");
                }
            }

            Console.WriteLine("Goodbye!");
        }

        private void ShowHelp()
        {
            Console.WriteLine(@"
Examples:
  Variables:
    let x = 10
    x = x + 5
    print x

  Functions:
    func add(a, b) { return a + b; }
    add(5, 3)
    
  Control flow:
    if (x > 10) { print ""large""; }
    while (x < 20) { x = x + 1; }
    
  Expressions:
    2 + 3 * 4
    ""hello "" + ""world""
    10 > 5 and 3 < 7
");
        }
    }

    // ===== MAIN PROGRAM =====
    class Program
    {
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "demo")
            {
                RunDemo();
            }
            else
            {
                new REPL().Run();
            }
        }

        static void RunDemo()
        {
            Console.WriteLine("=== Interpreter Demo ===\n");
            
            var interpreter = new Interpreter();
            
            Console.WriteLine("1. Variables and arithmetic:");
            interpreter.Execute(@"
                let x = 10
                let y = 20
                let sum = x + y
                print sum
            ");
            
            Console.WriteLine("\n2. Functions:");
            interpreter.Execute(@"
                func factorial(n) {
                    if (n <= 1) {
                        return 1;
                    }
                    return n * factorial(n - 1);
                }
                
                print factorial(5)
                print factorial(10)
            ");
            
            Console.WriteLine("\n3. Control flow:");
            interpreter.Execute(@"
                let i = 0
                while (i < 5) {
                    print i
                    i = i + 1
                }
            ");
            
            Console.WriteLine("\n4. Fibonacci:");
            interpreter.Execute(@"
                func fib(n) {
                    if (n <= 1) {
                        return n;
                    }
                    return fib(n - 1) + fib(n - 2);
                }
                
                let i = 0
                while (i < 10) {
                    print fib(i)
                    i = i + 1
                }
            ");
            
            Console.WriteLine("\n5. String operations:");
            interpreter.Execute(@"
                let greeting = ""Hello""
                let name = ""World""
                print greeting + "" "" + name
            ");
        }
    }
}
