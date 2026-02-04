// Compile: csc /out:JsonParser.exe JsonParser.cs
// Run: ./JsonParser.exe
// Or with dotnet: dotnet run JsonParser.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IntermediateCSharp
{
    // JSON parser with parsing, manipulation, and validation
    public abstract class JsonValue
    {
        public abstract string ToJsonString();
        public abstract bool Validate();
    }

    public class JsonObject : JsonValue
    {
        public Dictionary<string, JsonValue> Properties { get; set; } = new Dictionary<string, JsonValue>();

        public void Add(string key, JsonValue value) => Properties[key] = value;
        
        public JsonValue Get(string key) => Properties.ContainsKey(key) ? Properties[key] : null;

        public override string ToJsonString()
        {
            var items = Properties.Select(kvp => $"\"{kvp.Key}\":{kvp.Value.ToJsonString()}");
            return "{" + string.Join(",", items) + "}";
        }

        public override bool Validate()
        {
            return Properties.All(kvp => !string.IsNullOrEmpty(kvp.Key) && kvp.Value.Validate());
        }
    }

    public class JsonArray : JsonValue
    {
        public List<JsonValue> Items { get; set; } = new List<JsonValue>();

        public void Add(JsonValue value) => Items.Add(value);

        public override string ToJsonString()
        {
            return "[" + string.Join(",", Items.Select(i => i.ToJsonString())) + "]";
        }

        public override bool Validate()
        {
            return Items.All(i => i.Validate());
        }
    }

    public class JsonString : JsonValue
    {
        public string Value { get; set; }

        public JsonString(string value) => Value = value;

        public override string ToJsonString() => $"\"{EscapeString(Value)}\"";

        public override bool Validate() => Value != null;

        private string EscapeString(string str)
        {
            return str.Replace("\\", "\\\\")
                     .Replace("\"", "\\\"")
                     .Replace("\n", "\\n")
                     .Replace("\r", "\\r")
                     .Replace("\t", "\\t");
        }
    }

    public class JsonNumber : JsonValue
    {
        public double Value { get; set; }

        public JsonNumber(double value) => Value = value;

        public override string ToJsonString() => Value.ToString(CultureInfo.InvariantCulture);

        public override bool Validate() => !double.IsNaN(Value) && !double.IsInfinity(Value);
    }

    public class JsonBoolean : JsonValue
    {
        public bool Value { get; set; }

        public JsonBoolean(bool value) => Value = value;

        public override string ToJsonString() => Value ? "true" : "false";

        public override bool Validate() => true;
    }

    public class JsonNull : JsonValue
    {
        public override string ToJsonString() => "null";

        public override bool Validate() => true;
    }

    public class JsonParser
    {
        private string _json;
        private int _position;

        public JsonValue Parse(string json)
        {
            _json = json;
            _position = 0;
            SkipWhitespace();
            return ParseValue();
        }

        private JsonValue ParseValue()
        {
            SkipWhitespace();
            
            if (_position >= _json.Length)
                throw new Exception("Unexpected end of JSON");

            char c = _json[_position];

            if (c == '{') return ParseObject();
            if (c == '[') return ParseArray();
            if (c == '"') return ParseString();
            if (c == 't' || c == 'f') return ParseBoolean();
            if (c == 'n') return ParseNull();
            if (c == '-' || char.IsDigit(c)) return ParseNumber();

            throw new Exception($"Unexpected character: {c}");
        }

        private JsonObject ParseObject()
        {
            var obj = new JsonObject();
            Consume('{');
            SkipWhitespace();

            if (Peek() == '}')
            {
                Consume('}');
                return obj;
            }

            while (true)
            {
                SkipWhitespace();
                var key = ParseString().Value;
                SkipWhitespace();
                Consume(':');
                var value = ParseValue();
                obj.Add(key, value);
                SkipWhitespace();

                if (Peek() == '}')
                {
                    Consume('}');
                    break;
                }
                Consume(',');
            }

            return obj;
        }

        private JsonArray ParseArray()
        {
            var array = new JsonArray();
            Consume('[');
            SkipWhitespace();

            if (Peek() == ']')
            {
                Consume(']');
                return array;
            }

            while (true)
            {
                array.Add(ParseValue());
                SkipWhitespace();

                if (Peek() == ']')
                {
                    Consume(']');
                    break;
                }
                Consume(',');
            }

            return array;
        }

        private JsonString ParseString()
        {
            Consume('"');
            var sb = new StringBuilder();

            while (Peek() != '"')
            {
                char c = Consume();
                if (c == '\\')
                {
                    char next = Consume();
                    switch (next)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        default: throw new Exception($"Invalid escape sequence: \\{next}");
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }

            Consume('"');
            return new JsonString(sb.ToString());
        }

        private JsonNumber ParseNumber()
        {
            var sb = new StringBuilder();
            
            if (Peek() == '-')
                sb.Append(Consume());

            while (_position < _json.Length && (char.IsDigit(Peek()) || Peek() == '.' || Peek() == 'e' || Peek() == 'E' || Peek() == '+' || Peek() == '-'))
            {
                sb.Append(Consume());
            }

            if (double.TryParse(sb.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                return new JsonNumber(value);

            throw new Exception($"Invalid number: {sb}");
        }

        private JsonBoolean ParseBoolean()
        {
            if (Match("true"))
                return new JsonBoolean(true);
            if (Match("false"))
                return new JsonBoolean(false);
            throw new Exception("Invalid boolean value");
        }

        private JsonNull ParseNull()
        {
            if (Match("null"))
                return new JsonNull();
            throw new Exception("Invalid null value");
        }

        private bool Match(string text)
        {
            if (_position + text.Length > _json.Length)
                return false;

            for (int i = 0; i < text.Length; i++)
            {
                if (_json[_position + i] != text[i])
                    return false;
            }

            _position += text.Length;
            return true;
        }

        private void SkipWhitespace()
        {
            while (_position < _json.Length && char.IsWhiteSpace(_json[_position]))
                _position++;
        }

        private char Peek()
        {
            if (_position >= _json.Length)
                throw new Exception("Unexpected end of JSON");
            return _json[_position];
        }

        private char Consume()
        {
            return _json[_position++];
        }

        private void Consume(char expected)
        {
            if (Peek() != expected)
                throw new Exception($"Expected '{expected}' but found '{Peek()}'");
            _position++;
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== JSON Parser Demo ===\n");

            // Test 1: Parse JSON
            string jsonText = @"{
                ""name"": ""John Doe"",
                ""age"": 30,
                ""active"": true,
                ""address"": {
                    ""street"": ""123 Main St"",
                    ""city"": ""Springfield""
                },
                ""hobbies"": [""reading"", ""coding"", ""gaming""]
            }";

            var parser = new JsonParser();
            var jsonValue = parser.Parse(jsonText);
            
            Console.WriteLine("1. Parsed JSON:");
            Console.WriteLine(jsonValue.ToJsonString());
            Console.WriteLine($"Valid: {jsonValue.Validate()}\n");

            // Test 2: Build JSON programmatically
            var person = new JsonObject();
            person.Add("firstName", new JsonString("Jane"));
            person.Add("lastName", new JsonString("Smith"));
            person.Add("age", new JsonNumber(25));
            person.Add("isStudent", new JsonBoolean(true));
            
            var grades = new JsonArray();
            grades.Add(new JsonNumber(95.5));
            grades.Add(new JsonNumber(87.3));
            grades.Add(new JsonNumber(92.0));
            person.Add("grades", grades);

            Console.WriteLine("2. Programmatically built JSON:");
            Console.WriteLine(person.ToJsonString());
            Console.WriteLine($"Valid: {person.Validate()}\n");

            // Test 3: Manipulation
            var obj = (JsonObject)jsonValue;
            obj.Add("email", new JsonString("john@example.com"));
            obj.Add("salary", new JsonNumber(75000));
            
            Console.WriteLine("3. Modified JSON:");
            Console.WriteLine(obj.ToJsonString());

            // Test 4: Parse various types
            Console.WriteLine("\n4. Parsing various JSON types:");
            var testCases = new[]
            {
                ("Array", "[1, 2, 3, 4, 5]"),
                ("Boolean", "true"),
                ("Null", "null"),
                ("Number", "42.5"),
                ("String", "\"Hello, World!\""),
                ("Nested", "{\"a\":{\"b\":{\"c\":123}}}")
            };

            foreach (var (name, json) in testCases)
            {
                try
                {
                    var result = parser.Parse(json);
                    Console.WriteLine($"  {name}: {result.ToJsonString()} ✓");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  {name}: Error - {ex.Message}");
                }
            }

            Console.WriteLine("\n=== Demo Complete ===");
        }
    }
}
