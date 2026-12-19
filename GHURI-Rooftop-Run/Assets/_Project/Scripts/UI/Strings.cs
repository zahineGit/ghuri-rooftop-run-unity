namespace Ghuri
{
    public enum Lang { English, Bangla }

    /// <summary>
    /// All UI text, with English and Bangla side by side. Only English is shown for now because
    /// Unity's built-in Text can't shape Bangla conjuncts, which is why the Bangla logo is an image.
    /// Turning Bangla on needs a font that covers it plus a shaping text renderer. See "Next" in the README.
    /// </summary>
    public static class Strings
    {
        public static Lang Current = Lang.English;

        static readonly string[,] Table =
        {
            // key               English                         Bangla
            { "tap_to_run",      "TAP TO RUN",                   "দৌড়াতে ট্যাপ করো" },
            { "best",            "BEST",                         "সেরা" },
            { "score",           "SCORE",                        "স্কোর" },
            { "distance",        "DISTANCE",                     "দূরত্ব" },
            { "kites",           "KITES",                        "ঘুড়ি" },
            { "paused",          "PAUSED",                       "বিরতি" },
            { "resume",          "RESUME",                       "চালিয়ে যাও" },
            { "restart",         "RESTART",                      "আবার শুরু" },
            { "run_again",       "RUN AGAIN",                    "আবার দৌড়াও" },
            { "menu",            "MENU",                         "মেনু" },
            { "sound_on",        "SOUND ON",                     "শব্দ চালু" },
            { "sound_off",       "SOUND OFF",                    "শব্দ বন্ধ" },
            { "quality_high",    "QUALITY: HIGH",                "মান: উঁচু" },
            { "quality_low",     "QUALITY: LOW",                 "মান: নিচু" },
            { "quality_auto",    "QUALITY: AUTO",                "মান: অটো" },
            { "shake_on",        "SHAKE ON",                     "কাঁপুনি চালু" },
            { "shake_off",       "SHAKE OFF",                    "কাঁপুনি বন্ধ" },
            { "new_best",        "NEW BEST!",                    "নতুন রেকর্ড!" },
            { "near_miss",       "CLOSE ONE! +50",               "অল্পের জন্য! +৫০" },
            { "how_to_play",     "HOW TO PLAY",                  "কীভাবে খেলবে" },
            { "hint_lane",       "SWIPE LEFT / RIGHT",           "বামে / ডানে সোয়াইপ" },
            { "hint_jump",       "SWIPE UP TO JUMP",             "লাফাতে উপরে সোয়াইপ" },
            { "hint_slide",      "SWIPE DOWN TO SLIDE",          "পিছলাতে নিচে সোয়াইপ" },
            { "hint_glide",      "SWIPE UP, THEN HOLD TO GLIDE", "উপরে সোয়াইপ করে ধরে রাখো" },
            { "hint_lane_kb",    "A / D  OR  ARROWS",            "A / D বা তীর" },
            { "hint_jump_kb",    "W / SPACE TO JUMP",            "লাফাতে W / স্পেস" },
            { "hint_slide_kb",   "S / DOWN TO SLIDE",            "পিছলাতে S / নিচে" },
            { "hint_glide_kb",   "HOLD SPACE TO GLIDE",          "স্পেস ধরে রাখো" },
            { "hint_climb",      "SWIPE UP TO CLIMB",            "উঠতে উপরে সোয়াইপ" },
            { "hint_climb_kb",   "JUMP TO CLIMB UP",             "লাফিয়ে উপরে ওঠো" },
            { "hint_wallrun",    "TO THE WALL, THEN JUMP",       "দেয়ালের দিকে যাও, তারপর লাফ" },
            { "kite_wind",       "KITE WIND!",                   "ঘুড়ির হাওয়া!" },
            { "subtitle",        "ROOFTOP RUN",                  "ছাদের দৌড়" },
            { "chase",           "CHASE YOUR KITE ACROSS OLD DHAKA", "পুরান ঢাকার ছাদে ঘুড়ির পেছনে ছোটো" },
        };

        public static string Get(string key)
        {
            int col = Current == Lang.English ? 1 : 2;
            for (int i = 0; i < Table.GetLength(0); i++)
                if (Table[i, 0] == key) return Table[i, col];
            return key;
        }
    }
}
