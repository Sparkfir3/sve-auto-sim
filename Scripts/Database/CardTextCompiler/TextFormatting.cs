using System.Collections;
using System.Collections.Generic;

namespace SVESimulator.CardTextData
{
    public static class TextFormatting
    {
        private static readonly Dictionary<string, string> TextFormattingItems = new()
        {
            { "[attack]",       "<sprite name=atk>" },
            { "[defense]",      "<sprite name=def>" },
            { "[fanfare]",      "<sprite name=fanfare>" },
            { "[lastwords]",    "<sprite name=lastwords>" },
            { "[act]",          "<sprite name=act>" },
            { "[evolve]",       "<sprite name=evolve>" },

            { "[cost00]",       "<sprite name=cost0>" },
            { "[cost01]",       "<sprite name=cost1>" },
            { "[cost02]",       "<sprite name=cost2>" },
            { "[cost03]",       "<sprite name=cost3>" },
            { "[cost04]",       "<sprite name=cost4>" },
            { "[cost05]",       "<sprite name=cost5>" },
            { "[cost06]",       "<sprite name=cost6>" },
            { "[cost07]",       "<sprite name=cost7>" },
            { "[cost08]",       "<sprite name=cost8>" },
            { "[cost09]",       "<sprite name=cost9>" },
            { "[cost10]",       "<sprite name=cost10>" },
            { "[costX]",        "<sprite name=costX>" },

            { "[forestcraft]",  "<sprite name=forest>" },
            { "[forest]",       "<sprite name=forest>" },
            { "[swordcraft]",   "<sprite name=sword>" },
            { "[sword]",        "<sprite name=sword>" },
            { "[runecraft]",    "<sprite name=rune>" },
            { "[rune]",         "<sprite name=rune>" },
            { "[dragoncraft]",  "<sprite name=dragon>" },
            { "[dragon]",       "<sprite name=dragon>" },
            { "[abysscraft]",   "<sprite name=abyss>" },
            { "[abyss]",        "<sprite name=abyss>" },
            { "[havencraft]",   "<sprite name=haven>" },
            { "[haven]",        "<sprite name=haven>" },
            { "[neutral]",      "<sprite name=neutral>" },

            { "[engage]",       "<sprite name=engage>" },
            { "[quick]",        "<sprite name=quick>" },
            { "[q]",            "<sprite name=q>" },
            { "[feed]",         "<sprite name=feed>" },
        };

        public static string FormatCardText(string text)
        {
            if(!text.Contains("["))
                return text;
            foreach(var formattingInfo in TextFormattingItems)
            {
                (string key, string value) = (formattingInfo.Key, formattingInfo.Value);
                text = text.Replace(key, value);
                if(!text.Contains("["))
                    break;
            }
            return text;
        }
    }
}
