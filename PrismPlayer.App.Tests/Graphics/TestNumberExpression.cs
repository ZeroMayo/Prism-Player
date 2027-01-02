// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Globalization;
using NUnit.Framework;
using PrismPlayer.App.Utils;

namespace PrismPlayer.App.Tests.Graphics
{
    [TestFixture]
    public class TestNumberExpression
    {
        [TestCase("2 + 3 * 4", "14")]
        [TestCase("(2 + 3) * 4", "20")]
        [TestCase("10 - 3 - 2", "5")]
        [TestCase("8 / 2 * 2", "8")]
        [TestCase("-2^2", "-4")]
        [TestCase("2^3^2", "512")]
        [TestCase("2 * -3", "-6")]
        [TestCase("1.5 + 0.25", "1.75")]
        [TestCase("6 × 2 ÷ 3", "4")]
        public void TestExpressions(string expression, string expected)
        {
            Assert.That(NumberExpression.TryEvaluate(expression, true, CultureInfo.InvariantCulture, out string result), Is.True);
            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("")]
        [TestCase("2 +")]
        [TestCase("(2 + 3")]
        [TestCase("1 / 0")]
        [TestCase("(1 / 0) ^ 0")]
        [TestCase("2abc")]
        [TestCase("10^9999")]
        public void TestInvalidExpressions(string expression)
        {
            Assert.That(NumberExpression.TryEvaluate(expression, true, CultureInfo.InvariantCulture, out _), Is.False);
        }

        [Test]
        public void TestIntegerAndCultureSettings()
        {
            Assert.That(NumberExpression.TryEvaluate("3 / 2", false, CultureInfo.InvariantCulture, out _), Is.False);
            Assert.That(NumberExpression.TryEvaluate("6 / 2", false, CultureInfo.InvariantCulture, out string integer), Is.True);
            Assert.That(integer, Is.EqualTo("3"));
            Assert.That(NumberExpression.TryEvaluate("1,5 * 2", true, CultureInfo.GetCultureInfo("de-DE"), out string localized), Is.True);
            Assert.That(localized, Is.EqualTo("3"));
        }
    }
}
