namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    // A Lua table read from a SavedVariables file. Keys are Double (numbers)
    // or String; values are Double, String, Boolean, LuaTable or null.
    internal sealed class LuaTable
    {
        public Dictionary<Object, Object> Fields { get; } = new Dictionary<Object, Object>();

        public Object Get(Object key)
        {
            if (key is Int32 i)
            {
                key = (Double)i;
            }
            return key != null && this.Fields.TryGetValue(key, out var value) ? value : null;
        }

        public String GetString(Object key) => this.Get(key) as String;

        public LuaTable GetTable(Object key) => this.Get(key) as LuaTable;
    }

    // Small, forgiving parser for the files WoW writes into WTF/.../SavedVariables.
    // It understands `Name = value` assignments, tables with [key] = value,
    // name = value and positional entries, strings with escapes, long strings,
    // numbers, booleans, nil and comments. On garbage it skips ahead instead of
    // throwing, so a half-written file yields whatever could be read.
    internal sealed class LuaTableParser
    {
        private readonly String _text;
        private Int32 _pos;

        private LuaTableParser(String text)
        {
            this._text = text ?? "";
        }

        // Returns every top-level `Name = value` in the file.
        public static Dictionary<String, Object> ParseFile(String text)
        {
            var parser = new LuaTableParser(text);
            var result = new Dictionary<String, Object>(StringComparer.Ordinal);
            while (true)
            {
                parser.SkipTrivia();
                if (parser.AtEnd)
                {
                    break;
                }
                var name = parser.ReadName();
                if (name == null)
                {
                    parser._pos++; // not a name: skip a character and try again
                    continue;
                }
                parser.SkipTrivia();
                if (parser.Peek() != '=')
                {
                    continue;
                }
                parser._pos++;
                result[name] = parser.ReadValue();
            }
            return result;
        }

        private Boolean AtEnd => this._pos >= this._text.Length;

        private Char Peek(Int32 offset = 0) =>
            this._pos + offset < this._text.Length ? this._text[this._pos + offset] : '\0';

        private void SkipTrivia()
        {
            while (!this.AtEnd)
            {
                var c = this.Peek();
                if (Char.IsWhiteSpace(c))
                {
                    this._pos++;
                }
                else if (c == '-' && this.Peek(1) == '-')
                {
                    this._pos += 2;
                    var level = this.LongBracketLevel();
                    if (level >= 0)
                    {
                        this.ReadLongString(level);
                    }
                    else
                    {
                        while (!this.AtEnd && this.Peek() != '\n')
                        {
                            this._pos++;
                        }
                    }
                }
                else
                {
                    break;
                }
            }
        }

        private String ReadName()
        {
            var start = this._pos;
            if (!(Char.IsLetter(this.Peek()) || this.Peek() == '_'))
            {
                return null;
            }
            while (Char.IsLetterOrDigit(this.Peek()) || this.Peek() == '_')
            {
                this._pos++;
            }
            return this._text.Substring(start, this._pos - start);
        }

        private Object ReadValue()
        {
            this.SkipTrivia();
            var c = this.Peek();
            if (c == '{')
            {
                return this.ReadTable();
            }
            if (c == '"' || c == '\'')
            {
                return this.ReadQuotedString();
            }
            if (c == '[')
            {
                var level = this.LongBracketLevel();
                if (level >= 0)
                {
                    return this.ReadLongString(level);
                }
            }
            if (Char.IsDigit(c) || c == '-' || c == '.' || c == '+')
            {
                return this.ReadNumber();
            }
            var name = this.ReadName();
            switch (name)
            {
                case "true": return true;
                case "false": return false;
                case "nil": return null;
                case "inf": return Double.PositiveInfinity;
                case "nan": return Double.NaN;
                case null:
                    if (!this.AtEnd)
                    {
                        this._pos++; // unknown character: skip it
                    }
                    return null;
                default:
                    return null; // an identifier we don't evaluate
            }
        }

        private LuaTable ReadTable()
        {
            var table = new LuaTable();
            this._pos++; // {
            Double nextIndex = 1;
            while (true)
            {
                this.SkipTrivia();
                if (this.AtEnd)
                {
                    return table;
                }
                var c = this.Peek();
                if (c == '}')
                {
                    this._pos++;
                    return table;
                }
                if (c == ',' || c == ';')
                {
                    this._pos++;
                    continue;
                }

                var start = this._pos;
                if (c == '[' && this.LongBracketLevel() < 0)
                {
                    this._pos++;
                    var key = this.ReadValue();
                    this.SkipTrivia();
                    if (this.Peek() == ']')
                    {
                        this._pos++;
                    }
                    this.SkipTrivia();
                    if (this.Peek() == '=')
                    {
                        this._pos++;
                    }
                    var value = this.ReadValue();
                    if (key != null && value != null)
                    {
                        table.Fields[key] = value;
                    }
                }
                else if (Char.IsLetter(c) || c == '_')
                {
                    var save = this._pos;
                    var name = this.ReadName();
                    this.SkipTrivia();
                    if (this.Peek() == '=' && this.Peek(1) != '=')
                    {
                        this._pos++;
                        var value = this.ReadValue();
                        if (value != null)
                        {
                            table.Fields[name] = value;
                        }
                    }
                    else
                    {
                        this._pos = save;
                        var value = this.ReadValue();
                        if (value != null)
                        {
                            table.Fields[nextIndex] = value;
                        }
                        nextIndex++;
                    }
                }
                else
                {
                    var value = this.ReadValue();
                    if (value != null)
                    {
                        table.Fields[nextIndex] = value;
                    }
                    nextIndex++;
                }

                if (this._pos == start)
                {
                    this._pos++; // guarantee progress on garbage
                }
            }
        }

        private String ReadQuotedString()
        {
            var quote = this.Peek();
            this._pos++;
            var sb = new StringBuilder();
            while (!this.AtEnd)
            {
                var c = this._text[this._pos++];
                if (c == quote)
                {
                    break;
                }
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }
                if (this.AtEnd)
                {
                    break;
                }
                var e = this._text[this._pos++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'a': sb.Append('\a'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'v': sb.Append('\v'); break;
                    case '\n': sb.Append('\n'); break;
                    case '\r':
                        sb.Append('\n');
                        if (this.Peek() == '\n')
                        {
                            this._pos++;
                        }
                        break;
                    default:
                        if (Char.IsDigit(e))
                        {
                            // \ddd decimal byte escape. WoW writes UTF-8 bytes this way rarely; treat as Latin-1/byte.
                            var digits = e.ToString();
                            while (digits.Length < 3 && Char.IsDigit(this.Peek()))
                            {
                                digits += this._text[this._pos++];
                            }
                            sb.Append((Char)Math.Min(255, Int32.Parse(digits, CultureInfo.InvariantCulture)));
                        }
                        else
                        {
                            sb.Append(e); // \\ \" \' and anything unknown
                        }
                        break;
                }
            }
            return sb.ToString();
        }

        // At '[': returns the level of a long bracket ([[ = 0, [=[ = 1, ...) or -1.
        private Int32 LongBracketLevel()
        {
            if (this.Peek() != '[')
            {
                return -1;
            }
            var level = 0;
            while (this.Peek(1 + level) == '=')
            {
                level++;
            }
            return this.Peek(1 + level) == '[' ? level : -1;
        }

        private String ReadLongString(Int32 level)
        {
            this._pos += level + 2;
            if (this.Peek() == '\r')
            {
                this._pos++;
            }
            if (this.Peek() == '\n')
            {
                this._pos++;
            }
            var close = "]" + new String('=', level) + "]";
            var end = this._text.IndexOf(close, this._pos, StringComparison.Ordinal);
            if (end < 0)
            {
                end = this._text.Length;
            }
            var value = this._text.Substring(this._pos, end - this._pos);
            this._pos = Math.Min(this._text.Length, end + close.Length);
            return value;
        }

        private Object ReadNumber()
        {
            var start = this._pos;
            if (this.Peek() == '-' || this.Peek() == '+')
            {
                this._pos++;
            }
            if (this.Peek() == '0' && (this.Peek(1) == 'x' || this.Peek(1) == 'X'))
            {
                this._pos += 2;
                var hexStart = this._pos;
                while (Uri.IsHexDigit(this.Peek()))
                {
                    this._pos++;
                }
                var negative = this._text[start] == '-';
                return Int64.TryParse(this._text.Substring(hexStart, this._pos - hexStart), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex)
                    ? (negative ? -hex : hex) * 1.0
                    : (Object)null;
            }
            while (Char.IsDigit(this.Peek()) || this.Peek() == '.' || this.Peek() == 'e' || this.Peek() == 'E'
                || ((this.Peek() == '-' || this.Peek() == '+') && (this.Peek(-1) == 'e' || this.Peek(-1) == 'E')))
            {
                this._pos++;
            }
            var text = this._text.Substring(start, this._pos - start);
            if (text == "-" && this.ReadName() is String word)
            {
                return word == "inf" ? Double.NegativeInfinity : (Object)null; // -inf
            }
            return Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : (Object)null;
        }
    }
}
