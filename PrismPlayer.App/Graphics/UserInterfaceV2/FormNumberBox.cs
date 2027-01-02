// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Globalization;
using osu.Framework.Input;

namespace PrismPlayer.App.Graphics.UserInterfaceV2
{
    public partial class FormNumberBox : FormTextBox
    {
        private readonly bool allowDecimals;

        public FormNumberBox(bool allowDecimals = false)
        {
            this.allowDecimals = allowDecimals;
        }

        internal override InnerTextBox CreateTextBox() => new InnerNumberBox(allowDecimals)
        {
            SelectAllOnFocus = true,
        };

        internal partial class InnerNumberBox : InnerTextBox
        {
            private readonly bool allowDecimals;
            private readonly bool signedInput;
            public bool AllowNegative { get; set; }

            public InnerNumberBox(bool allowDecimals, bool? allowNegative = null)
            {
                this.allowDecimals = allowDecimals;
                signedInput = allowNegative.HasValue;
                AllowNegative = allowNegative ?? false;
                // Numeric input types filter out the minus sign in the framework.
                InputProperties = new TextInputProperties(signedInput ? TextInputType.Text : allowDecimals ? TextInputType.Decimal : TextInputType.Number, false);
            }

            protected override bool CanAddCharacter(char character)
            {
                if (!signedInput)
                    return base.CanAddCharacter(character);

                return base.CanAddCharacter(character) &&
                       (char.IsAsciiDigit(character) || (AllowNegative && character == '-') ||
                        (allowDecimals && CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator.Contains(character)));
            }
        }
    }
}
