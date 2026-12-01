using System;
using System.Globalization;

namespace LittlePeeps
{
    // The one abbreviation rule for resource amounts. Wallets and prices are read side by side — a
    // build card's cost against the bar above it, an age price against the same bar — so they have to
    // shorten numbers identically, or the comparison the player is making quietly lies to them.
    //
    // The two entry points differ ONLY in a trailing ".0" below 100:
    //   Abbreviate        — a fixed amount (price, quota, hint): 50 → "50", 0.5 → "0.5".
    //   AbbreviateBalance — the live wallet: 15 → "15.0". The bar shows several resources in a row,
    //                       and "15" next to "42.3" would read as two different kinds of number.
    public static class ResourceFormat
    {
        private static readonly string[] Suffixes = { "", "k", "M", "B", "T" };

        // Below this the label shows tenths: small numbers are where a fraction of a unit matters.
        private const decimal TenthsBelow = 100m;

        public static string Abbreviate(float value) => Format(value, keepZeroTenth: false);

        public static string AbbreviateBalance(float value) => Format(value, keepZeroTenth: true);

        // Below 100: one decimal (42.98 → "42.9"). 100..9999: whole number. From 10000 on: up to 4 digits
        // + a suffix letter (1_256_000 → "1256k", 10_000 → "10k"), stepping to the next suffix only when
        // the floored value would need a 5th digit, so the number stays ≤ 9999.
        // Always floors (never rounds up) so the label only shows fully-earned amounts — 1.59 reads as
        // "1.5". The stored amount stays a precise float; only this display is truncated.
        private static string Format(float value, bool keepZeroTenth)
        {
            // A float holds ~7 significant digits, and the float → decimal conversion rounds to exactly
            // that. This drops the binary noise (0.3 accumulated as 0.29999998f) that would otherwise
            // floor one tenth short and show "0.2" for a wallet that has 0.3.
            decimal v = (decimal)value;

            if (Math.Abs(v) < TenthsBelow)
            {
                decimal tenths = Math.Floor(v * 10m) / 10m;
                return tenths.ToString(keepZeroTenth ? "0.0" : "0.#", CultureInfo.InvariantCulture);
            }

            int tier = 0;
            while (Math.Abs(v) >= 10000m && tier < Suffixes.Length - 1)
            {
                v /= 1000m;
                tier++;
            }

            return Math.Floor(v).ToString(CultureInfo.InvariantCulture) + Suffixes[tier];
        }
    }
}
