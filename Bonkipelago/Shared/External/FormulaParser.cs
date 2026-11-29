using System;
using System.Collections.Generic;

namespace Bonkipelago
{
    internal sealed class FormulaParser
    {
        internal readonly string Text;
        internal int Index;
        readonly int _chestNumber;
        readonly int _previousPrice;

        internal FormulaParser(string text, int chestNumber, int previousPrice)
        {
            Text = text;
            _chestNumber = chestNumber;
            _previousPrice = previousPrice;
        }

        internal void SkipWhitespace()
        {
            while (Index < Text.Length && (Text[Index] == ' ' || Text[Index] == '\t' || Text[Index] == '\r' || Text[Index] == '\n'))
                Index++;
        }

        bool BeginsWith(string text)
        {
            return Index + text.Length <= Text.Length && string.CompareOrdinal(Text, Index, text, 0, text.Length) == 0;
        }

        internal double ReadComparison()
        {
            var value = ReadAddition();
            while (true)
            {
                SkipWhitespace();
                string op = null;
                if (BeginsWith("==")) op = "==";
                else if (BeginsWith("!=")) op = "!=";
                else if (BeginsWith("<=")) op = "<=";
                else if (BeginsWith(">=")) op = ">=";
                else if (BeginsWith("<")) op = "<";
                else if (BeginsWith(">")) op = ">";
                if (op == null)
                    return value;
                Index += op.Length;
                var right = ReadAddition();
                var ok = op == "==" ? value == right
                    : op == "!=" ? value != right
                    : op == "<=" ? value <= right
                    : op == ">=" ? value >= right
                    : op == "<" ? value < right
                    : value > right;
                value = ok ? 1d : 0d;
            }
        }

        double ReadAddition()
        {
            var value = ReadMultiplication();
            while (true)
            {
                SkipWhitespace();
                if (Index >= Text.Length || (Text[Index] != '+' && Text[Index] != '-'))
                    return value;
                var op = Text[Index];
                Index++;
                var right = ReadMultiplication();
                value = op == '+' ? value + right : value - right;
            }
        }

        double ReadMultiplication()
        {
            var value = ReadSignedValue();
            while (true)
            {
                SkipWhitespace();
                if (Index >= Text.Length || (Text[Index] != '*' && Text[Index] != '/'))
                    return value;
                var op = Text[Index];
                Index++;
                var right = ReadSignedValue();
                if (op == '*')
                    value *= right;
                else
                {
                    if (right == 0)
                        throw new FormatException("Division by zero");
                    value /= right;
                }
            }
        }

        double ReadSignedValue()
        {
            SkipWhitespace();
            if (Index < Text.Length && Text[Index] == '-')
            {
                Index++;
                return -ReadSignedValue();
            }
            return ReadValue();
        }

        double ReadValue()
        {
            SkipWhitespace();
            if (Index >= Text.Length)
                throw new FormatException("Expected a value");
            var ch = Text[Index];
            if (IsDigit(ch))
                return ReadNumber();
            if (IsLetter(ch))
            {
                var name = ReadName();
                SkipWhitespace();
                if (Index < Text.Length && Text[Index] == '(')
                    return ReadFunction(name);
                if (name == "n")
                    return _chestNumber;
                if (name == "prev")
                    return _previousPrice;
                throw new FormatException("Unknown name " + name);
            }
            if (ch == '(')
            {
                Index++;
                var value = ReadComparison();
                SkipWhitespace();
                if (Index >= Text.Length || Text[Index] != ')')
                    throw new FormatException("Expected )");
                Index++;
                return value;
            }
            throw new FormatException("Expected a value");
        }

        double ReadFunction(string name)
        {
            Index++;
            var args = new List<double>();
            SkipWhitespace();
            if (Index < Text.Length && Text[Index] == ')')
                Index++;
            else
            {
                while (true)
                {
                    args.Add(ReadComparison());
                    SkipWhitespace();
                    if (Index < Text.Length && Text[Index] == ',')
                    {
                        Index++;
                        continue;
                    }
                    if (Index < Text.Length && Text[Index] == ')')
                    {
                        Index++;
                        break;
                    }
                    throw new FormatException("Expected )");
                }
            }
            if (name == "round")
            {
                if (args.Count != 1)
                    throw new FormatException("round needs 1 value");
                return ChestPrice.RoundHalfUp(args[0]);
            }
            if (name == "min" || name == "max")
            {
                if (args.Count != 2)
                    throw new FormatException(name + " needs 2 values");
                return name == "min" ? Math.Min(args[0], args[1]) : Math.Max(args[0], args[1]);
            }
            if (name == "pow")
            {
                if (args.Count != 2)
                    throw new FormatException("pow needs 2 values");
                var value = Math.Pow(args[0], args[1]);
                if (double.IsNaN(value) || double.IsInfinity(value))
                    throw new FormatException("Not a number");
                return value;
            }
            throw new FormatException("Unknown name " + name);
        }

        double ReadNumber()
        {
            var start = Index;
            while (Index < Text.Length && IsDigit(Text[Index]))
                Index++;
            if (Index + 1 < Text.Length && Text[Index] == '.' && IsDigit(Text[Index + 1]))
            {
                Index++;
                while (Index < Text.Length && IsDigit(Text[Index]))
                    Index++;
            }
            return double.Parse(Text.Substring(start, Index - start), System.Globalization.CultureInfo.InvariantCulture);
        }

        string ReadName()
        {
            var start = Index;
            Index++;
            while (Index < Text.Length && IsLetter(Text[Index]))
                Index++;
            return Text.Substring(start, Index - start);
        }

        static bool IsLetter(char ch)
        {
            return (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z');
        }

        static bool IsDigit(char ch)
        {
            return ch >= '0' && ch <= '9';
        }
    }
}