// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;

namespace PrismPlayer.App.Utils
{
    /// <summary>Evaluates arithmetic entered into a number field.</summary>
    internal static class NumberExpression
    {
        public static bool TryEvaluate(string text, bool allowDecimals, CultureInfo culture, out string result)
        {
            result = string.Empty;
            if (string.IsNullOrWhiteSpace(text) || text.Length > 256)
                return false;

            try
            {
                double value = new Parser(text, allowDecimals, culture).Evaluate();
                if (!allowDecimals && value != Math.Truncate(value))
                    return false;

                result = (value == 0 ? 0 : value).ToString(allowDecimals ? "G15" : "0", culture);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private sealed class Parser
        {
            private readonly string text;
            private readonly bool allowDecimals;
            private readonly CultureInfo culture;
            private int position;

            public Parser(string text, bool allowDecimals, CultureInfo culture)
            {
                this.text = text.Replace('×', '*').Replace('÷', '/');
                this.allowDecimals = allowDecimals;
                this.culture = culture;
            }

            public double Evaluate()
            {
                double value = expression();
                skipWhitespace();
                if (position != text.Length)
                    throw new FormatException();
                return finite(value);
            }

            private double expression()
            {
                double value = term();
                while (true)
                {
                    if (take('+'))
                        value = finite(value + term());
                    else if (take('-'))
                        value = finite(value - term());
                    else
                        return value;
                }
            }

            private double term()
            {
                double value = unary();
                while (true)
                {
                    if (take('*'))
                        value = finite(value * unary());
                    else if (take('/'))
                    {
                        double divisor = unary();
                        if (divisor == 0)
                            throw new FormatException();
                        value = finite(value / divisor);
                    }
                    else
                        return value;
                }
            }

            private double unary()
            {
                if (take('+'))
                    return unary();
                if (take('-'))
                    return -unary();

                double value = primary();
                return take('^') ? finite(Math.Pow(value, unary())) : value;
            }

            private double primary()
            {
                if (take('('))
                {
                    double value = expression();
                    if (!take(')'))
                        throw new FormatException();
                    return value;
                }

                skipWhitespace();
                int start = position;
                while (position < text.Length && char.IsAsciiDigit(text[position]))
                    position++;

                string separator = culture.NumberFormat.NumberDecimalSeparator;
                if (allowDecimals && position < text.Length && text.AsSpan(position).StartsWith(separator, StringComparison.Ordinal))
                {
                    position += separator.Length;
                    while (position < text.Length && char.IsAsciiDigit(text[position]))
                        position++;
                }

                if (position < text.Length && (text[position] == 'e' || text[position] == 'E'))
                {
                    position++;
                    if (position < text.Length && (text[position] == '+' || text[position] == '-'))
                        position++;
                    while (position < text.Length && char.IsAsciiDigit(text[position]))
                        position++;
                }

                if (!double.TryParse(text.AsSpan(start, position - start), NumberStyles.Float, culture, out double number))
                    throw new FormatException();
                return finite(number);
            }

            private bool take(char character)
            {
                skipWhitespace();
                if (position >= text.Length || text[position] != character)
                    return false;
                position++;
                return true;
            }

            private void skipWhitespace()
            {
                while (position < text.Length && char.IsWhiteSpace(text[position]))
                    position++;
            }

            private static double finite(double value) =>
                double.IsFinite(value) ? value : throw new FormatException();
        }
    }
}
