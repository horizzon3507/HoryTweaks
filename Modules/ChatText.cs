using System;
using System.Text;

namespace HoryTweaks;

internal static class ChatText
{
    // Thanks to g0aty
    private const int MaxExpansion = 5;
    private const int ScalarLimit = 0x20000;
    private static readonly string[][] Replacements = Build();

    private static string[][] Build()
    {
        // Allocate only Unicode pages used by the moderation table.
        var table = new string[ScalarLimit >> 8][];
        void Set(int code, string replacement)
        {
            if (replacement.Length > MaxExpansion) throw new InvalidOperationException("Chat replacement exceeds buffer capacity.");
            var page = table[code >> 8] ??= new string[256];
            page[code & 255] = replacement;
        }

        void Map(string characters, string replacement)
        {
            foreach (var rune in characters.EnumerateRunes()) Set(rune.Value, replacement);
        }

        void Numbers(int code, int first, int last, int step = 1)
        {
            for (int i = first; i <= last; i += step) Set(code++, i.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        void Symbols(int code, string replacements)
        {
            foreach (string value in replacements.Split(' ')) Set(code++, value);
        }

        Map("ªàáâãäåāăǎɑαадạảấầẩẫậắằẳẵặ⒜ⓐａ", "a");
        Map("ÀÁÂÃÄÅĀĂǍΑΔΛλАДẠẢẤẦẨẪẬẮẰẲẴẶÅ∆∧⊿⌆⏃⏄⏅Ⓐ▲△★☆⼈⼊⽕ㅅＡ♲♳♴♵♶♷♸♹♺♻⚠︽︿♠♣♤♧", "A");
        Map("æ", "ae");
        Map("Æ", "AE");
        Map("ЪЬъь⒝ⓑ♭", "b");
        Map("ßБВвⒷ", "B");
        Map("Ы", "bl");
        Map("ы", "bi");
        Map("¢©çсς⊂⊄⊆⊊⒞ⓒㄷｃﾧ￠㈂㉢", "c");
        Map("ㄸﾨ", "cc");
        Map("ÇС℃Ⓒ⼕⼖⿷【〖ㄈＣ", "C");
        Map("đðδ₫∂⒟ⓓㆳｄ♩♪", "d");
        Map("ÐĐⒹＤ", "D");
        Map("èéêëēěεеёẹẻẽếềểễệ℮⒠ⓔ⺋⺒ｅ", "e");
        Map("£ÈÉÊËĒĚΕΞΣξЁЕẸẺẼẾỀỂỄỆ€∈∉∊∑Ⓔモㅌㆯ㈋㉫Ｅミ", "E");
        Map("ƒ⒡ⓕｆ", "f");
        Map("℉ⒻＦ", "F");
        Map("ﬀ", "ff");
        Map("ﬁ", "fi");
        Map("ﬂ", "fl");
        Map("ﬃ", "ffi");
        Map("ﬄ", "ffl");
        Map("ɡℊ⒢ⓖｇ", "g");
        Map("Ⓖ⼛Ｇ", "G");
        Map("ℏ⒣ⓗん", "h");
        Map("ΗНнⒽ⧺", "H");
        Map("⧻", "HH");
        Map("¦¡ìíîïĩīιⅰ↑↕⇧Ⓘ┆┇┊┋╎╏⬆⬇〡㆐㇑︴ｉ￤", "i");
        Map("ÌÍÎÏĨĪΙⅠ↓⇩∣⒤ⓘ⼁ㅣ︱︳ￜＩ", "I");
        Map("Ⅳⅳ", "iv");
        Map("Ⅵⅵ", "vi");
        Map("Ⅶⅶ", "vii");
        Map("Ⅷⅷ", "viii");
        Map("ⅱ〢‼", "ii");
        Map("Ⅱ‖", "II");
        Map("ⅲ〣", "iii");
        Map("Ⅲ", "III");
        Map("Юю", "io");
        Map("⒥ⓙｊ", "j");
        Map("Ⓙ㆜Ｊ", "J");
        Map("⒦ⓚｋ", "k");
        Map("ΚκКкⓀＫ㉿", "K");
        Map("⒧ⓛｌ│┃▎▏⎱", "l");
        Map("ⓁＬ⎿ㆹ㇄㇏㇗㇙㇜㇟└┕┖┗⻌⻍⻎⿺しじ", "L");
        Map("║", "ll");
        Map("ḿⓜｍ", "m");
        Map("МмḾⓂ𝖬Ｍ", "M");
        Map("ñńňǹηЛПлпⓝｎ⺆⺇⼌⼍⼑⾨⾾⿵れㄇ︵︷︹︻﹇", "n");
        Map("ÑŃŇǸΝИЙийⓃ𝖭Ｎℵ", "N");
        Map("№", "No");
        Map("¤òóôõöøōŏơǒοσφоọỏốồổỗộớờởỡợ∅⊕⊖⊗⊘⊙⏀⏁⏂⒪■□▢▣▤▥▦▧▨▩▪▫◆◇◈◉◊○◌◍◎●◐◑◒◓◦◯☉☯♡♢♥♦✿❀⦿㆕ㅁㅇ㇣ㇿ㈄㈇㉤㉧㋺ｏﾷ￮〼", "o");
        Map("ÒÓÔÕÖØŌŎƠǑΘΟΦΩθОФфỌỎỐỒỔỖỘỚỜỞỠỢΩⓄ▇█▉▊▋▱♼♽⚽⚾⼝⼞⿴〇〄Ｏ", "O");
        Map("⓪⓿０ㄖ", "0");
        Map("œ", "oe");
        Map("Œ", "OE");
        Map("ⓟｐþÞρр", "p");
        Map("Ⓟ𝖯ＰΡР⼙⼫ㄕㄗㆡ", "P");
        Map("ⓠｑ", "q");
        Map("Ⓠ𝖰Ｑ", "Q");
        Map("ⓡｒΓ⎾┌┍┎┏╒╓╔╭⺁⼚⼴⽧⿸「『ㄏㄬㆷ", "r");
        Map("Ⓡ𝖱Ｒ­®Яя", "R");
        Map("ⓢｓ", "s");
        Map("$Ⓢ𝖲Ｓ⎰∫∮∾ㄎㆶ＄", "S");
        Map("∬", "ss");
        Map("∭", "sss");
        Map("ⓣｔ⺊⼔⼗⼘〸ㆺㇶ㈦㈩", "t");
        Map("Ⓣ𝖳ＴΤτТт⏇⏉┬┭┮┯┰┱┲┳╤╥╦⺅ィイㄒￓ", "T");
        Map("〹", "tt");
        Map("µũūŭưǔǖǘǚǜцụủứừúửữự⒰ⓤ㇃ｕ︶︸︺︼﹈υ", "u");
        Map("ŨŪŬƯǓǕǗǙǛЦỤỦÚỨỪỬỮỰ∪℧Ⓤ⿶ひびぴＵ", "U");
        Map("˅ⅴ∨⒱ⓥ▼▽✓㇢︾﹀ｖ", "v");
        Map("Ⅴ∀ⓋＶ", "V");
        Map("ⓦｗωшщ", "w");
        Map("Ⓦ𝖶ＷШЩ₩￦", "W");
        Map("ⓧｘχхⅹ〆〤×", "x");
        Map("Ⓧ𝖷ＸΧХⅩ╳ㄨㆫ", "X");
        Map("⽹〷", "XX");
        Map("ⓨｙýÿУуỳỵỷỹ", "y");
        Map("Ⓨ𝖸Ｙ￥¥ÝΥỲỴỶỸㄚㆩ", "Y");
        Map("ⓩｚ", "z");
        Map("Ⓩ𝖹ＺΖζ⼄㆚㇠", "Z");
        Map("³ЗЭзэ∃∋⺕⼹るろョヨヺㄋ㇋㇌㇡", "3");
        foreach (char first in "①⑴⒈") Numbers(first, 1, 20);
        foreach (char first in "❶➀➊") Numbers(first, 1, 10);
        Numbers('１', 1, 9);
        Numbers('⓵', 1, 10);
        Numbers('⓫', 11, 20);
        Numbers('㉑', 21, 35);
        Numbers('㊱', 36, 50);
        Numbers('㉈', 10, 80, 10);
        Map("＠﹫", "@");
        Map("＾⌅㆟", "^");
        Map("℀", "ac");
        Map("℅", "co");
        Map("℡", "TEL");
        Map("™", "TM");
        Map("℻", "FAX");
        Map("ⅸ", "ix");
        Map("Ⅸ", "IX");
        Map("ⅺ", "xi");
        Map("Ⅺ", "XI");
        Map("ⅻ", "xii");
        Map("Ⅻ", "XII");
        Map("㉐", "PTE");
        // Unicode compatibility symbols, indexed by code point within each block.
        Symbols('㋌', "Hg erg eV LTD");
        Symbols('㍱', "hPa da AU bar oV pc dm dm2 dm3 IU");
        Symbols('㎀', "pA nA uA mA kA KB MB GB cal kcal pF nF uF ug mg kg");
        Symbols('㎐', "Hz kHz MHz GHz Thz ul ml dl kl fm nm um mm cm km mm2");
        Symbols('㎠', "cm2 m2 km2 mm3 cm3 m3 km3 ms ms2 Pa kPa MPa GPa rad rads rads2");
        Symbols('㎰', "ps ns us ms pV nV uV mV kW MV pW nW uW mW kW MW");
        Symbols('㏀', "kO MO am Bq cc cd Ckg Co dB Gy ha HP in KK KM kt");
        Symbols('㏐', "lm ln log lx mb mil mol pH pm PPM PR sr Sv Wb Vm Am");
        Map("㏿", "gal");
        Map("-;.'\\/,、；!", " ");
        return table;
    }

    private static string Lookup(string text, ref int index)
    {
        int scalar = text[index];
        if (char.IsHighSurrogate(text[index]) && char.IsSurrogatePair(text, index))
            scalar = char.ConvertToUtf32(text, index++);
        return scalar < ScalarLimit ? Replacements[scalar >> 8]?[scalar & 255] : null;
    }

    internal static string Normalize(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            int start = i;
            string first = Lookup(text, ref i);
            if (first != null) return Replace(text, start, first, i + 1);
        }
        return text;
    }

    private static string Replace(string text, int start, string first, int next)
    {
        // The longest replacement has five characters. Keep normal chat messages on the stack.
        Span<char> buffer = text.Length <= 120 ? stackalloc char[120 * MaxExpansion] : new char[checked(text.Length * MaxExpansion)];
        text.AsSpan(0, start).CopyTo(buffer);
        first.AsSpan().CopyTo(buffer[start..]);
        int written = start + first.Length;
        // Copy untouched spans verbatim, including unpaired UTF-16 surrogates.
        for (int i = next; i < text.Length; i++)
        {
            int before = i;
            string replacement = Lookup(text, ref i);
            if (replacement == null)
            {
                buffer[written++] = text[before];
                if (before != i) buffer[written++] = text[i];
            }
            else if (replacement.Length == 1) buffer[written++] = replacement[0];
            else
            {
                replacement.AsSpan().CopyTo(buffer[written..]);
                written += replacement.Length;
            }
        }
        return new string(buffer[..written]);
    }
}
