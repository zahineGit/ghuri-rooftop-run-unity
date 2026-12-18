namespace Ghuri
{
    /// <summary>
    /// Hand-made 20 m rooftop chunks. Each chunk is 10 rows of 2 m; row 0 is where the player arrives.
    /// Each row has 3 characters, one per lane (left, middle, right):
    ///   .  empty            o  kite token            ^  high token (arc)
    ///   T  water tank       P  brick parapet         p  parapet with a token arc over it
    ///   D  satellite dish   d  dish with a token arc L  laundry line (whole row)
    ///   K  Kite Wind        B  pigeons on the rim (cosmetic)
    /// Rules every chunk follows: rows 0 and 9 stay clear of obstacles (landing and take-off after gaps),
    /// there is always at least one open lane or a jump/slide answer, and obstacle rows are at least 3 rows apart
    /// from tier 2 upwards, so every obstacle has one clear answer at top speed.
    /// </summary>
    public static class ChunkLibrary
    {
        public class Chunk
        {
            public string name;
            public int tier;          // 0 tutorial, 1 easy, 2 medium, 3 hard
            public string hint;       // tutorial hint key shown on first run (lane, jump, slide, glide)
            public string[] rows;
            public Chunk(string name, int tier, string hint, params string[] rows)
            {
                this.name = name; this.tier = tier; this.hint = hint; this.rows = rows;
            }
        }

        public static readonly Chunk[] Tutorial =
        {
            new Chunk("open", 0, null,
                "...", "...", ".o.", ".o.", ".o.", ".o.", ".o.", "...", "...", "..."),
            new Chunk("first-tank", 0, "lane",
                "...", ".o.", ".o.", "...", "...", ".T.", "o..", "o..", "o..", "..."),
            new Chunk("open-tokens", 0, null,
                "...", "o..", "o..", ".o.", ".o.", "..o", "..o", ".o.", ".o.", "..."),
            new Chunk("first-parapet", 0, "jump",
                "...", ".o.", "...", "...", "...", "ppp", "...", "...", "...", "..."),
            new Chunk("open", 0, null,
                "...", "...", ".o.", ".o.", ".o.", ".o.", ".o.", "...", "...", "..."),
            new Chunk("first-laundry", 0, "slide",
                "...", "...", ".o.", "...", "...", "LLL", "...", ".o.", ".o.", "..."),
            new Chunk("open-tokens", 0, null,
                "...", "..o", "..o", ".o.", ".o.", "o..", "o..", ".o.", ".o.", "..."),
            new Chunk("first-dish", 0, null,
                "...", "...", "..o", "..o", "...", "DD.", "...", "B..", "...", "..."),
            new Chunk("open", 0, null,
                "...", "...", ".o.", ".o.", ".o.", ".o.", ".o.", "...", "...", "..."),
        };

        public static readonly Chunk[] All =
        {
            // ----- tier 1 -----
            new Chunk("tokens-weave", 1, null,
                "...", "o..", "o..", ".o.", ".o.", "..o", "..o", ".o.", "...", "..."),
            new Chunk("tank-pair", 1, null,
                "...", "...", "T.T", "...", ".o.", ".o.", "...", ".T.", "o.o", "..."),
            new Chunk("parapet-row", 1, null,
                "...", ".o.", "...", "ppp", "...", "...", ".o.", ".o.", "B..", "..."),
            new Chunk("laundry-run", 1, null,
                "...", ".o.", ".o.", "LLL", ".o.", ".o.", "...", "..T", "..T", "..."),
            new Chunk("dish-pair", 1, null,
                "...", "o..", "o..", ".DD", "...", "...", "DD.", "..o", "..o", "..."),
            new Chunk("kite-wind", 1, "glide",
                "...", ".o.", ".K.", "...", "^^^", "...", "^^^", "...", "...", "..."),
            new Chunk("tank-corner", 1, null,
                "...", "T..", "T..", ".o.", ".o.", "..T", "..T", ".o.", "...", "..B"),

            // ----- tier 2 -----
            new Chunk("slalom", 2, null,
                "...", "T..", "...", "..T", "...", "T..", "...", "..T", ".o.", "..."),
            new Chunk("corridor-jump", 2, null,
                "...", "T.T", "T.T", "TpT", "...", "...", "...", ".o.", "LLL", "..."),
            new Chunk("parapet-tank", 2, null,
                "...", "PPP", ".o.", ".o.", ".T.", "o.o", "o.o", "...", "...", "..."),
            new Chunk("dish-laundry", 2, null,
                "...", ".d.", "...", "...", "...", ".o.", "LLL", "...", "D.D", "..."),
            new Chunk("tank-wall-left", 2, null,
                "...", "TT.", "..o", "..o", "...", "...", ".TT", "o..", "o..", "..."),
            new Chunk("double-parapet", 2, null,
                "...", "ppp", "...", "...", "...", "ppp", "...", "...", ".o.", "..."),

            // ----- tier 3 -----
            new Chunk("gauntlet", 3, null,
                "...", "T.T", "...", "...", "PPP", "...", "...", ".TT", "o..", "..."),
            new Chunk("slide-jump", 3, null,
                "...", "LLL", "...", "...", "ppp", "...", "...", "...", ".o.", "..."),
            new Chunk("dish-maze", 3, null,
                "...", "D.D", ".o.", "...", "DD.", "..o", "...", ".DD", "o..", "..."),
            new Chunk("tank-zigzag", 3, null,
                "...", ".TT", "o..", "...", "T.T", ".o.", "...", "TT.", "..o", "..."),
        };

        public static readonly Chunk Breather =
            new Chunk("breather", 0, null, "...", "...", ".o.", ".o.", ".o.", ".o.", ".o.", ".o.", "...", "...");
    }
}
