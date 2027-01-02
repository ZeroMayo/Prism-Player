// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace PrismPlayer.App.Online
{
    /// <summary>Translates displayed chat messages with a limit on concurrent requests.</summary>
    internal static class LiveChatTranslation
    {
        private static readonly SemaphoreSlim requests = new SemaphoreSlim(3);

        public static bool CanTranslate(LiveChatReplayMessage message) =>
            message.Kind is LiveChatReplayMessageKind.Text or LiveChatReplayMessageKind.Paid or LiveChatReplayMessageKind.Membership
            && !string.IsNullOrWhiteSpace(message.Text);

        public static async Task<string?> TranslateAsync(LiveChatReplayMessage message, Func<string, CancellationToken, Task<string>> translate, CancellationToken cancellationToken)
        {
            if (!CanTranslate(message))
                return null;

            await requests.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                string translated = (await translate(message.Text, cancellationToken).ConfigureAwait(false)).Trim();
                cancellationToken.ThrowIfCancellationRequested();
                return string.IsNullOrWhiteSpace(translated) || translated == message.Text.Trim() ? null : translated;
            }
            finally
            {
                requests.Release();
            }
        }
    }
}
