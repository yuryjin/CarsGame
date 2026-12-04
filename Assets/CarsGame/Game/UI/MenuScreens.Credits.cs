using TMPro;
using UnityEngine;

namespace RacingGame
{
    public sealed partial class MenuScreens
    {
        /// <summary>
        /// Third-party recordings the game plays. The CC BY 3.0 ones require this attribution to reach players;
        /// names, titles and licences stay untranslated. Sources: the CREDITS.txt files in Tools/audio.
        /// </summary>
        public static readonly string[] SoundCredits =
        {
            "\"Engine-loop heavy vehicle/tank\" by Nayckron and qubodup, opengameart.org/content/engine-loop-heavy-vehicletank. "
                + "License: CC BY 3.0 (creativecommons.org/licenses/by/3.0). Changes: excerpt, loop seam, level, mono.",
            "\"Car tire squeal skid loop\" by Tom Haigh (audible-edge), loop by qubodup, opengameart.org/content/car-tire-squeal-skid-loop. "
                + "License: CC BY 3.0 (creativecommons.org/licenses/by/3.0). Changes: resampled, loop seam, level.",
            "CC0 recordings: \"Quad Bike_ATV Engine\" by Alex Fitzwater, \"Truck_Idle\" by FreeCarSoundsGaming (freesound.org); "
                + "racing car engine loops by domasx2, gunshot packs (opengameart.org); sound packs by Kenney (kenney.nl).",
        };

        private void BuildCredits(RectTransform root)
        {
            var content = UiFactory.Scroll(Header(root, "credits.title", showWallet: false), "CreditsScroll", Vector2.zero, Vector2.zero);
            var intro = Item(content, "CreditsIntro", Compact ? 96f : 72f, false);
            Label(intro, "Text", Loc.Get("credits.sounds"), 26f, Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            for (int i = 0; i < SoundCredits.Length; i++)
            {
                var row = Item(content, "SoundCredit" + i, Compact ? 190f : 136f);
                var text = UiFactory.Text(row, "Text", SoundCredits[i], 20f, TextAlignmentOptions.TopLeft,
                    Vector2.zero, Vector2.one, new Vector2(16f, 10f), new Vector2(-16f, -10f));
                UiFactory.SetOutline(text, 0f);
            }
        }
    }
}
