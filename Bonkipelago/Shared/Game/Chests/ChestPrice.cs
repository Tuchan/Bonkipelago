using System;
using System.Collections.Generic;

namespace Bonkipelago
{
    internal static class ChestPrice
    {
        internal const int MaxPrice = 999999999;
        internal const string DefaultFormula = "min(50, round(2 * (pow(1.22, n) - 1) + 2 * n))";

        internal static int ForChest(IReadOnlyList<int> prices, string formula, int chestNumber)
        {
            var text = string.IsNullOrWhiteSpace(formula) ? DefaultFormula : formula;
            try
            {
                return FromFirstChest(prices, text, chestNumber);
            }
            catch (FormatException)
            {
                if (text == DefaultFormula)
                    return 0;
                return FromFirstChest(prices, DefaultFormula, chestNumber);
            }
        }

        static int FromFirstChest(IReadOnlyList<int> prices, string formula, int chestNumber)
        {
            var prev = 0;
            var price = 0;
            for (var n = 0; n <= chestNumber; n++)
            {
                if (n < prices.Count)
                    price = prices[n];
                else
                {
                    var parser = new FormulaParser(formula, n, prev);
                    var parsed = parser.ReadComparison();
                    parser.SkipWhitespace();
                    if (parser.Index != parser.Text.Length)
                        throw new FormatException("Unexpected text");
                    if (double.IsNaN(parsed) || double.IsInfinity(parsed))
                        throw new FormatException("Not a number");
                    var value = RoundHalfUp(parsed);
                    if (value < 0)
                        price = 0;
                    else if (value > MaxPrice)
                        price = MaxPrice;
                    else
                        price = (int)value;
                }
                prev = price;
            }
            return price;
        }

        internal static long RoundHalfUp(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new FormatException("Not a number");
            if (value >= MaxPrice)
                return MaxPrice;
            if (value <= -MaxPrice)
                return -MaxPrice;
            return (long)Math.Floor(value + 0.5);
        }
    }
}