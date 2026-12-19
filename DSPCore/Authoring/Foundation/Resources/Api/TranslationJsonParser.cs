using System;
using System.Collections.Generic;
using System.Text;

namespace DSPCore;

/// <summary>
/// 翻译两层级 JSON 的最小解析器，只接受 <c>{ "键": { "语言": "译文" } }</c>，不依赖外部 JSON 库。
/// Minimal two-level translation JSON parser that only accepts <c>{ "key": { "language": "text" } }</c> and needs no external JSON library.
/// </summary>
internal static class TranslationJsonParser
{
    internal static Dictionary<string, string> ParseFlat(string json)
    {
        if (json == null)
        {
            throw new ArgumentNullException(nameof(json));
        }

        int i = 0;
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        SkipWhitespace(json, ref i);
        if (i >= json.Length)
        {
            throw Error(TranslationIssueKind.InvalidJson, i, "empty input");
        }

        Expect(json, ref i, '{');
        SkipWhitespace(json, ref i);
        if (Peek(json, i) == '}')
        {
            i++;
        }
        else
        {
            while (true)
            {
                SkipWhitespace(json, ref i);
                int keyOffset = i;
                string key = ReadString(json, ref i);
                SkipWhitespace(json, ref i);
                Expect(json, ref i, ':');
                SkipWhitespace(json, ref i);
                string value = ReadString(json, ref i);
                if (result.ContainsKey(key))
                {
                    throw Error(TranslationIssueKind.DuplicateKey, keyOffset, $"duplicate key '{key}'");
                }

                result.Add(key, value);
                SkipWhitespace(json, ref i);
                char separator = Next(json, ref i);
                if (separator == '}')
                {
                    break;
                }

                if (separator != ',')
                {
                    throw Error(TranslationIssueKind.InvalidJson, i - 1, "expected ',' or '}'");
                }
            }
        }

        SkipWhitespace(json, ref i);
        if (i != json.Length)
        {
            throw Error(TranslationIssueKind.InvalidJson, i, "trailing content");
        }

        return result;
    }

    internal static Dictionary<string, Dictionary<string, string>> Parse(string json)
    {
        if (json == null)
        {
            throw new ArgumentNullException(nameof(json));
        }

        int i = 0;
        var result = new Dictionary<string, Dictionary<string, string>>(CountEntries(json), StringComparer.Ordinal);
        SkipWhitespace(json, ref i);
        if (i >= json.Length)
        {
            throw Error(TranslationIssueKind.InvalidJson, i, "empty input");
        }

        Expect(json, ref i, '{');
        SkipWhitespace(json, ref i);
        if (Peek(json, i) == '}')
        {
            i++;
        }
        else
        {
            while (true)
            {
                SkipWhitespace(json, ref i);
                int keyOffset = i;
                string key = ReadString(json, ref i);
                SkipWhitespace(json, ref i);
                Expect(json, ref i, ':');
                SkipWhitespace(json, ref i);
                Dictionary<string, string> languages = ReadLanguageMap(json, ref i, key);
                if (result.ContainsKey(key))
                {
                    throw Error(TranslationIssueKind.DuplicateKey, keyOffset, $"duplicate key '{key}'");
                }

                result.Add(key, languages);
                SkipWhitespace(json, ref i);
                char separator = Next(json, ref i);
                if (separator == '}')
                {
                    break;
                }

                if (separator != ',')
                {
                    throw Error(TranslationIssueKind.InvalidJson, i - 1, "expected ',' or '}'");
                }
            }
        }

        SkipWhitespace(json, ref i);
        if (i != json.Length)
        {
            throw Error(TranslationIssueKind.InvalidJson, i, "trailing content");
        }

        return result;
    }

    private static Dictionary<string, string> ReadLanguageMap(string json, ref int i, string key)
    {
        var languages = new Dictionary<string, string>(5, StringComparer.Ordinal);
        Expect(json, ref i, '{');
        SkipWhitespace(json, ref i);
        if (Peek(json, i) == '}')
        {
            i++;
            return languages;
        }

        while (true)
        {
            SkipWhitespace(json, ref i);
            int offset = i;
            string language = ReadString(json, ref i);
            SkipWhitespace(json, ref i);
            Expect(json, ref i, ':');
            SkipWhitespace(json, ref i);
            string text = ReadString(json, ref i);
            if (languages.ContainsKey(language))
            {
                throw Error(TranslationIssueKind.DuplicateLanguage, offset, $"duplicate language '{language}' for key '{key}'");
            }

            languages.Add(language, text);
            SkipWhitespace(json, ref i);
            char separator = Next(json, ref i);
            if (separator == '}')
            {
                return languages;
            }

            if (separator != ',')
            {
                throw Error(TranslationIssueKind.InvalidJson, i - 1, "expected ',' or '}'");
            }
        }
    }

    private static string ReadString(string json, ref int i)
    {
        Expect(json, ref i, '"');
        int start = i;
        while (i < json.Length && json[i] != '"' && json[i] != '\\')
        {
            if (json[i] < ' ') throw Error(TranslationIssueKind.InvalidJson, i, "unescaped control character");
            i++;
        }

        if (i < json.Length && json[i] == '"')
        {
            string fast = json.Substring(start, i - start);
            i++;
            return fast;
        }

        var builder = new StringBuilder();
        builder.Append(json, start, i - start);
        while (true)
        {
            char current = Next(json, ref i);
            if (current == '"')
            {
                return builder.ToString();
            }

            if (current != '\\')
            {
                if (current < ' ') throw Error(TranslationIssueKind.InvalidJson, i - 1, "unescaped control character");
                builder.Append(current);
                continue;
            }

            char escape = Next(json, ref i);
            switch (escape)
            {
                case '"': builder.Append('"'); break;
                case '\\': builder.Append('\\'); break;
                case '/': builder.Append('/'); break;
                case 'b': builder.Append('\b'); break;
                case 'f': builder.Append('\f'); break;
                case 'n': builder.Append('\n'); break;
                case 'r': builder.Append('\r'); break;
                case 't': builder.Append('\t'); break;
                case 'u':
                    if (i + 4 > json.Length)
                    {
                        throw Error(TranslationIssueKind.InvalidJson, i, "invalid \\u escape");
                    }

                    int code = 0;
                    for (int hexIndex = 0; hexIndex < 4; hexIndex++)
                    {
                        int hex = HexDigit(json[i + hexIndex]);
                        if (hex < 0)
                        {
                            throw Error(TranslationIssueKind.InvalidJson, i + hexIndex, "invalid \\u escape");
                        }

                        code = (code << 4) | hex;
                    }

                    builder.Append((char)code);
                    i += 4;
                    break;
                default:
                    throw Error(TranslationIssueKind.InvalidJson, i - 1, $"invalid escape '\\{escape}'");
            }
        }
    }

    private static void SkipWhitespace(string json, ref int i)
    {
        while (i < json.Length && (json[i] == ' ' || json[i] == '\t' || json[i] == '\r' || json[i] == '\n' || json[i] == '\uFEFF'))
        {
            i++;
        }
    }

    private static int CountEntries(string json)
    {
        int count = 0;
        int at = 0;
        while ((at = json.IndexOf(": {", at, StringComparison.Ordinal)) >= 0)
        {
            count++;
            at += 3;
        }

        return count;
    }

    private static int HexDigit(char c)
    {
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= 'a' && c <= 'f') return c - 'a' + 10;
        if (c >= 'A' && c <= 'F') return c - 'A' + 10;
        return -1;
    }

    private static char Peek(string json, int i) => i < json.Length ? json[i] : '\0';

    private static char Next(string json, ref int i)
    {
        if (i >= json.Length)
        {
            throw Error(TranslationIssueKind.InvalidJson, i, "unexpected end of input");
        }

        return json[i++];
    }

    private static void Expect(string json, ref int i, char expected)
    {
        if (Next(json, ref i) != expected)
        {
            throw Error(TranslationIssueKind.InvalidJson, i - 1, $"expected '{expected}'");
        }
    }

    private static TranslationJsonFormatException Error(TranslationIssueKind kind, int offset, string message) =>
        new TranslationJsonFormatException(kind, offset, message);
}

/// <summary>
/// 翻译 JSON 解析失败时携带问题类别和偏移量的异常。
/// Exception carrying the issue kind and offset when translation JSON parsing fails.
/// </summary>
internal sealed class TranslationJsonFormatException : FormatException
{
    internal TranslationJsonFormatException(TranslationIssueKind kind, int offset, string message)
        : base(message + " at offset " + offset)
    {
        Kind = kind;
        Offset = offset;
    }

    internal TranslationIssueKind Kind { get; }

    internal int Offset { get; }
}
