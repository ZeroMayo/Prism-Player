// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Globalization;
using PrismPlayer.App.Utils;
using osu.Framework.Input;
using osu.Framework.Input.Events;

namespace PrismPlayer.App.Graphics.UserInterfaceV2
{
    public partial class FormNumberBox : FormTextBox
    {
        private readonly bool allowDecimals;

        public FormNumberBox(bool allowDecimals = false)
        {
            this.allowDecimals = allowDecimals;
        }

        internal override InnerTextBox CreateTextBox() => new InnerNumberBox(allowDecimals, allowNegative: true, allowExpressions: true)
        {
            SelectAllOnFocus = true,
        };

        internal partial class InnerNumberBox : InnerTextBox
        {
            private readonly bool allowDecimals;
            private readonly bool signedInput;
            private readonly bool allowExpressions;
            private string lastCommittedValue = string.Empty;
            public bool AllowNegative { get; set; }

            public InnerNumberBox(bool allowDecimals, bool? allowNegative = null, bool allowExpressions = false)
            {
                this.allowDecimals = allowDecimals;
                this.allowExpressions = allowExpressions;
                signedInput = allowNegative.HasValue || allowExpressions;
                AllowNegative = allowNegative ?? false;
                // Numeric input types filter out the minus sign in the framework.
                InputProperties = new TextInputProperties(signedInput ? TextInputType.Text : allowDecimals ? TextInputType.Decimal : TextInputType.Number, false);

                if (allowExpressions)
                    OnCommit += commitExpression;
            }

            protected override void OnFocus(FocusEvent e)
            {
                lastCommittedValue = Current.Value;
                base.OnFocus(e);
            }

            private void commitExpression(osu.Framework.Graphics.UserInterface.TextBox box, bool isNew)
            {
                if (string.IsNullOrWhiteSpace(Text))
                {
                    lastCommittedValue = string.Empty;
                    return;
                }

                if (NumberExpression.TryEvaluate(Text, allowDecimals, CultureInfo.CurrentCulture, out string result))
                {
                    Text = result;
                    lastCommittedValue = result;
                }
                else
                {
                    Text = lastCommittedValue;
                    NotifyInputError();
                }
            }

            protected override bool CanAddCharacter(char character)
            {
                if (!signedInput)
                    return base.CanAddCharacter(character);

                return base.CanAddCharacter(character) &&
                       (char.IsAsciiDigit(character) || (AllowNegative && character == '-') ||
                        (allowExpressions && ("+-*/^()×÷ eE".Contains(character))) ||
                        (allowDecimals && CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator.Contains(character)));
            }
        }
    }
}
