using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FYP.CardContent
{
    /// <summary>
    /// Lexically validates a single RFC 8259 JSON value before Json.NET maps it.
    /// JsonTextReader deliberately accepts several non-standard extensions, so
    /// both persisted and remotely supplied content enter through this gate.
    /// </summary>
    public static class Rfc8259JsonGate
    {
        private const int MaxDepth = 64;

        public static void Validate(string json)
        {
            if (json == null)
            {
                throw new JsonReaderException("JSON cannot be null.");
            }

            new Parser(json).ParseDocument();
        }

        public static JObject ParseObject(string json)
        {
            Validate(json);
            using (var reader = new JsonTextReader(new System.IO.StringReader(json))
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Decimal
            })
            {
                JToken token = JToken.Load(reader, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                if (token.Type != JTokenType.Object)
                {
                    throw new JsonReaderException("JSON root must be an object.");
                }

                return (JObject)token;
            }
        }

        private sealed class Parser
        {
            private readonly string json;
            private int index;

            public Parser(string json)
            {
                this.json = json;
            }

            public void ParseDocument()
            {
                SkipWhitespace();
                if (AtEnd)
                {
                    Fail("JSON cannot be empty.");
                }

                ParseValue(0);
                SkipWhitespace();
                if (!AtEnd)
                {
                    Fail("JSON contains additional root content.");
                }
            }

            private void ParseValue(int containerDepth)
            {
                if (AtEnd)
                {
                    Fail("JSON value is incomplete.");
                }

                switch (Current)
                {
                    case '{':
                        ParseObject(containerDepth);
                        return;
                    case '[':
                        ParseArray(containerDepth);
                        return;
                    case '"':
                        ParseString();
                        return;
                    case 't':
                        ParseLiteral("true");
                        return;
                    case 'f':
                        ParseLiteral("false");
                        return;
                    case 'n':
                        ParseLiteral("null");
                        return;
                    case '-':
                    case '0':
                    case '1':
                    case '2':
                    case '3':
                    case '4':
                    case '5':
                    case '6':
                    case '7':
                    case '8':
                    case '9':
                        ParseNumber();
                        return;
                    default:
                        Fail("Invalid JSON value.");
                        return;
                }
            }

            private void ParseObject(int parentDepth)
            {
                int containerDepth = EnterContainer(parentDepth);
                Consume('{');
                SkipWhitespace();
                if (TryConsume('}'))
                {
                    return;
                }

                while (true)
                {
                    if (AtEnd || Current != '"')
                    {
                        Fail("Object property names must be double-quoted strings.");
                    }

                    ParseString();
                    SkipWhitespace();
                    Consume(':');
                    SkipWhitespace();
                    ParseValue(containerDepth);
                    SkipWhitespace();
                    if (TryConsume('}'))
                    {
                        return;
                    }

                    Consume(',');
                    SkipWhitespace();
                    if (!AtEnd && Current == '}')
                    {
                        Fail("Trailing commas are not valid JSON.");
                    }
                }
            }

            private void ParseArray(int parentDepth)
            {
                int containerDepth = EnterContainer(parentDepth);
                Consume('[');
                SkipWhitespace();
                if (TryConsume(']'))
                {
                    return;
                }

                while (true)
                {
                    ParseValue(containerDepth);
                    SkipWhitespace();
                    if (TryConsume(']'))
                    {
                        return;
                    }

                    Consume(',');
                    SkipWhitespace();
                    if (!AtEnd && Current == ']')
                    {
                        Fail("Trailing commas are not valid JSON.");
                    }
                }
            }

            private void ParseString()
            {
                Consume('"');
                while (!AtEnd)
                {
                    char character = Current;
                    index++;
                    if (character == '"')
                    {
                        return;
                    }

                    if (character < 0x20)
                    {
                        Fail("Unescaped control character in string.");
                    }

                    if (character == '\\')
                    {
                        ParseEscapeSequence();
                        continue;
                    }

                    if (char.IsHighSurrogate(character))
                    {
                        if (AtEnd || !char.IsLowSurrogate(Current))
                        {
                            Fail("High surrogate must be followed by a low surrogate.");
                        }

                        index++;
                        continue;
                    }

                    if (char.IsLowSurrogate(character))
                    {
                        Fail("Low surrogate must follow a high surrogate.");
                    }
                }

                Fail("Unterminated string.");
            }

            private void ParseEscapeSequence()
            {
                if (AtEnd)
                {
                    Fail("Incomplete string escape.");
                }

                char escape = Current;
                index++;
                if (escape == '"' || escape == '\\' || escape == '/' ||
                    escape == 'b' || escape == 'f' || escape == 'n' ||
                    escape == 'r' || escape == 't')
                {
                    return;
                }

                if (escape != 'u')
                {
                    Fail("Invalid string escape.");
                }

                char character = ReadUnicodeEscapeCharacter();
                if (char.IsHighSurrogate(character))
                {
                    if (AtEnd || Current != '\\')
                    {
                        Fail("High surrogate escape must be followed by a low surrogate escape.");
                    }

                    index++;
                    if (AtEnd || Current != 'u')
                    {
                        Fail("High surrogate escape must be followed by a low surrogate escape.");
                    }

                    index++;
                    char lowSurrogate = ReadUnicodeEscapeCharacter();
                    if (!char.IsLowSurrogate(lowSurrogate))
                    {
                        Fail("High surrogate escape must be followed by a low surrogate escape.");
                    }

                    return;
                }

                if (char.IsLowSurrogate(character))
                {
                    Fail("Low surrogate escape must follow a high surrogate escape.");
                }
            }

            private char ReadUnicodeEscapeCharacter()
            {
                int codeUnit = 0;
                for (int count = 0; count < 4; count++)
                {
                    if (AtEnd || !IsHex(Current))
                    {
                        Fail("Unicode escape must contain four hexadecimal digits.");
                    }

                    codeUnit = (codeUnit * 16) + HexValue(Current);
                    index++;
                }

                return (char)codeUnit;
            }

            private void ParseNumber()
            {
                TryConsume('-');
                if (AtEnd)
                {
                    Fail("Number is incomplete.");
                }

                if (TryConsume('0'))
                {
                    if (!AtEnd && IsDigit(Current))
                    {
                        Fail("Numbers cannot have leading zeroes.");
                    }
                }
                else
                {
                    if (AtEnd || !IsDigitOneToNine(Current))
                    {
                        Fail("Number has no integer part.");
                    }

                    index++;
                    while (!AtEnd && IsDigit(Current))
                    {
                        index++;
                    }
                }

                if (TryConsume('.'))
                {
                    if (AtEnd || !IsDigit(Current))
                    {
                        Fail("Number fraction has no digits.");
                    }

                    while (!AtEnd && IsDigit(Current))
                    {
                        index++;
                    }
                }

                if (!AtEnd && (Current == 'e' || Current == 'E'))
                {
                    index++;
                    if (!AtEnd && (Current == '+' || Current == '-'))
                    {
                        index++;
                    }

                    if (AtEnd || !IsDigit(Current))
                    {
                        Fail("Number exponent has no digits.");
                    }

                    while (!AtEnd && IsDigit(Current))
                    {
                        index++;
                    }
                }
            }

            private void ParseLiteral(string literal)
            {
                for (int character = 0; character < literal.Length; character++)
                {
                    if (AtEnd || Current != literal[character])
                    {
                        Fail("Invalid JSON literal.");
                    }

                    index++;
                }
            }

            private int EnterContainer(int parentDepth)
            {
                int depth = parentDepth + 1;
                if (depth > MaxDepth)
                {
                    Fail("Maximum nesting depth of " + MaxDepth + " exceeded.");
                }

                return depth;
            }

            private void SkipWhitespace()
            {
                while (!AtEnd && (Current == ' ' || Current == '\t' || Current == '\r' || Current == '\n'))
                {
                    index++;
                }
            }

            private bool TryConsume(char expected)
            {
                if (AtEnd || Current != expected)
                {
                    return false;
                }

                index++;
                return true;
            }

            private void Consume(char expected)
            {
                if (!TryConsume(expected))
                {
                    Fail("Expected '" + expected + "'.");
                }
            }

            private bool AtEnd
            {
                get { return index >= json.Length; }
            }

            private char Current
            {
                get { return json[index]; }
            }

            private void Fail(string message)
            {
                throw new JsonReaderException(message + " Character position " + index + ".");
            }

            private static bool IsDigit(char character)
            {
                return character >= '0' && character <= '9';
            }

            private static bool IsDigitOneToNine(char character)
            {
                return character >= '1' && character <= '9';
            }

            private static bool IsHex(char character)
            {
                return (character >= '0' && character <= '9') ||
                       (character >= 'a' && character <= 'f') ||
                       (character >= 'A' && character <= 'F');
            }

            private static int HexValue(char character)
            {
                if (character >= '0' && character <= '9')
                {
                    return character - '0';
                }

                if (character >= 'a' && character <= 'f')
                {
                    return character - 'a' + 10;
                }

                return character - 'A' + 10;
            }
        }
    }
}
