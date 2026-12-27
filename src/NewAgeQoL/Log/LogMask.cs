using System.Text;
using System.Text.RegularExpressions;

namespace NewAgeQoL
{
    internal static class LogMask
    {
        private static readonly Encoding Bytes = Encoding.GetEncoding(28591);
        private static readonly Regex SignIn = new Regex(@"(Authorization: )[^\r\n]*");

        internal static byte[] Clean(byte[] data, int count, bool cut)
        {
            if (data == null || count <= 0) return null;
            string text = Bytes.GetString(data, 0, count);
            if (cut)
            {
                int line = text.IndexOf('\n');
                text = line < 0 ? "" : text.Substring(line + 1);
            }
            return Bytes.GetBytes(SignIn.Replace(text, "$1[hidden]"));
        }
    }
}
