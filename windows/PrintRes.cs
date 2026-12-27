using System.Drawing;

namespace RAK3
{
    static class PrintRes
    {
        static Image sheet;
        public static Image InstructionImage()
        {
            if (sheet == null)
                using (var stream = typeof(PrintRes).Assembly.GetManifestResourceStream("RAK3.Guide.png"))
                using (var original = new Bitmap(stream))
                    sheet = new Bitmap(original);
            return sheet;
        }
    }
}
