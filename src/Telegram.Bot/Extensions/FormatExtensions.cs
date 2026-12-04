using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Telegram.Bot.Types;

namespace Telegram.Bot.Extensions;

#pragma warning disable MA0001, MA0007, MA0076, IDE0055

/// <summary>Helpers/Extensions for MarkdownV2 texts</summary>
public static class Markdown
{
    /// <summary>Generate MarkdownV2 text from the Message Text or Caption</summary>
    /// <param name="msg">The message</param>
    public static string? ToMarkdown(this Message msg)
    {
        if (msg.Text != null) return ToMarkdown(msg.Text, msg.Entities);
        if (msg.Caption != null) return ToMarkdown(msg.Caption, msg.CaptionEntities);
        return null;
    }

    /// <summary>Converts the (plain text + entities) format used by Telegram messages into a <a href="https://core.telegram.org/bots/api/#markdownv2-style">MarkdownV2 text</a></summary>
    /// <param name="message">The plain text, typically obtained from <see cref="Message.Text"/></param>
    /// <param name="entities">The array of formatting entities, typically obtained from <see cref="Message.Entities"/></param>
    /// <returns>The message text with MarkdownV2 formattings </returns>
    public static string ToMarkdown(string message, MessageEntity[]? entities)
    {
        if (entities == null || entities.Length == 0) return Escape(message);
        var closings = new List<(int offset, string md)>();
        var sb = new StringBuilder(message);
        int entityIndex = 0;
        var nextEntity = entities[entityIndex];
        bool inBlockQuote = false;
        char lastCh = '\0';
        for (int offset = 0, i = 0; ; offset++, i++)
        {
            while (closings.Count != 0 && offset == closings[0].offset)
            {
                var md = closings[0].md;
                closings.RemoveAt(0);
                if (i > 0 && md[0] == '_' && sb[i - 1] == '_') md = '\r' + md;
                if (md[0] == '>') { inBlockQuote = false; md = md[1..]; if (lastCh != '\n' && i < sb.Length && sb[i] != '\n') md += '\n'; }
                sb.Insert(i, md); i += md.Length;
            }
            if (i == sb.Length) break;
            if (lastCh == '\n' && inBlockQuote) sb.Insert(i++, '>');
            for (; offset == nextEntity?.Offset; nextEntity = ++entityIndex < entities.Length ? entities[entityIndex] : null)
            {
                if (EntityToMD.TryGetValue(nextEntity.Type, out var md))
                {
                    var closing = (nextEntity.Offset + nextEntity.Length, md);
                    if (md[0] is '[' or '!')
                    {
                        if (nextEntity.Type is MessageEntityType.TextLink)
                            closing.md = $"]({nextEntity.Url?.Replace("\\", "\\\\").Replace(")", "\\)").Replace(">", "%3E")})";
                        else if (nextEntity.Type is MessageEntityType.TextMention)
                            closing.md = $"](tg://user?id={nextEntity.User?.Id})";
                        else if (nextEntity.Type is MessageEntityType.CustomEmoji)
                            closing.md = $"](tg://emoji?id={nextEntity.CustomEmojiId})";
                        else if (nextEntity.Type is MessageEntityType.DateTime)
                        {
                            closing.md = string.IsNullOrEmpty(nextEntity.DateTimeFormat) ? "" : $"&format={nextEntity.DateTimeFormat}";
                            closing.md = $"](tg://time?unix={((DateTimeOffset)nextEntity.UnixTime!.Value).ToUnixTimeSeconds()}{closing.md})";
                        }
                    }
                    else if (md[0] == '>')
                    { inBlockQuote = true; md = lastCh is not '\n' and not '\0' ? "\n>" : ">"; }
                    else if (nextEntity.Type is MessageEntityType.Pre)
                        md = $"```{nextEntity.Language}\n";
                    int index = ~closings.BinarySearch(closing, Comparer<(int, string)>.Create((x, y) => x.Item1.CompareTo(y.Item1) | 1));
                    closings.Insert(index, closing);
                    if (i > 0 && md[0] == '_' && sb[i - 1] == '_') md = '\r' + md;
                    sb.Insert(i, md); i += md.Length;
                }
            }
            switch (lastCh = sb[i])
            {
                case '_': case '*': case '~': case '#': case '+': case '-': case '=': case '.': case '!':
                case '[': case ']': case '(': case ')': case '{': case '}': case '>': case '|': case '\\':
                    if (closings.Count != 0 && closings[0].md[0] == '`') break;
                    goto case '`';
                case '`':
                    sb.Insert(i++, '\\');
                    break;
            }
        }
        return sb.ToString();
    }

    private static readonly Dictionary<MessageEntityType, string> EntityToMD = new()
    {
        [MessageEntityType.Bold] = "*",
        [MessageEntityType.Italic] = "_",
        [MessageEntityType.Code] = "`",
        [MessageEntityType.Pre] = "```",
        [MessageEntityType.TextLink] = "[",
        [MessageEntityType.TextMention] = "[",
        [MessageEntityType.Underline] = "__",
        [MessageEntityType.Strikethrough] = "~",
        [MessageEntityType.Spoiler] = "||",
        [MessageEntityType.CustomEmoji] = "![",
        [MessageEntityType.Blockquote] = ">",
        [MessageEntityType.ExpandableBlockquote] = ">||",
        [MessageEntityType.DateTime] = "![",
    };

    /// <summary>Insert backslashes in front of MarkdownV2 reserved characters</summary>
    /// <param name="text">The text to escape</param>
    /// <returns>The escaped text (may return null if input is null)</returns>
    [return: NotNullIfNotNull(nameof(text))]
    public static string? Escape(string? text)
    {
        if (text == null) return null;
        StringBuilder? sb = null;
        for (int index = 0, added = 0; index < text.Length; index++)
        {
            switch (text[index])
            {
                case '_': case '*': case '~': case '`': case '#': case '+': case '-': case '=': case '.': case '!':
                case '[': case ']': case '(': case ')': case '{': case '}': case '>': case '|': case '\\':
                    sb ??= new StringBuilder(text, text.Length + 32);
                    sb.Insert(index + added++, '\\');
                    break;
            }
        }
        return sb?.ToString() ?? text;
    }
}

/// <summary>Helpers/Extensions for HTML texts</summary>
public static class HtmlText
{
    /// <summary>Generate HTML text from the Message Text or Caption</summary>
    /// <param name="msg">The message</param>
    public static string? ToHtml(this Message msg)
    {
        if (msg.Text != null) return ToHtml(msg.Text, msg.Entities);
        if (msg.Caption != null) return ToHtml(msg.Caption, msg.CaptionEntities);
        return null;
    }

    /// <summary>Converts the (plain text + entities) format used by Telegram messages into an <a href="https://core.telegram.org/bots/api/#html-style">HTML-formatted text</a></summary>
    /// <param name="message">The plain text, typically obtained from <see cref="Message.Text"/></param>
    /// <param name="entities">The array of formatting entities, typically obtained from <see cref="Message.Entities"/></param>
    /// <returns>The message text with HTML formatting tags</returns>
    public static string ToHtml(string message, MessageEntity[]? entities)
    {
        if (entities == null || entities.Length == 0) return Escape(message);
        var closings = new List<(int offset, string tag)>();
        var sb = new StringBuilder(message);
        int entityIndex = 0;
        var nextEntity = entities[entityIndex];
        for (int offset = 0, i = 0; ; offset++, i++)
        {
            while (closings.Count != 0 && offset == closings[0].offset)
            {
                var tag = closings[0].tag;
                sb.Insert(i, tag); i += tag.Length;
                closings.RemoveAt(0);
            }
            if (i == sb.Length) break;
            for (; offset == nextEntity?.Offset; nextEntity = ++entityIndex < entities.Length ? entities[entityIndex] : null)
            {
                if (EntityToTag.TryGetValue(nextEntity.Type, out var tag))
                {
                    var closing = (nextEntity.Offset + nextEntity.Length, $"</{tag}>");
                    if (tag[0] == 'a')
                    {
                        if (nextEntity.Type is MessageEntityType.TextLink)
                            tag = $"<a href=\"{Escape(nextEntity.Url)}\">";
                        else if (nextEntity.Type is MessageEntityType.TextMention)
                            tag = $"<a href=\"tg://user?id={nextEntity.User?.Id}\">";
                    }
                    else if (nextEntity.Type is MessageEntityType.CustomEmoji)
                        tag = $"<tg-emoji emoji-id=\"{nextEntity.CustomEmojiId}\">";
                    else if (nextEntity.Type is MessageEntityType.Pre && !string.IsNullOrEmpty(nextEntity.Language))
                    {
                        closing.Item2 = "</code></pre>";
                        tag = $"<pre><code class=\"language-{nextEntity.Language}\">";
                    }
                    else if (nextEntity.Type is MessageEntityType.ExpandableBlockquote)
                        tag = "<blockquote expandable>";
                    else if (nextEntity.Type is MessageEntityType.DateTime)
                    {
                        tag = string.IsNullOrEmpty(nextEntity.DateTimeFormat) ? null : $" format=\"{nextEntity.DateTimeFormat}\"";
                        tag = $"<tg-time unix=\"{((DateTimeOffset)nextEntity.UnixTime!.Value).ToUnixTimeSeconds()}\"{tag}>";
                    }
                    else
                        tag = $"<{tag}>";
                    int index = ~closings.BinarySearch(closing, Comparer<(int, string)>.Create((x, y) => x.Item1.CompareTo(y.Item1) | 1));
                    closings.Insert(index, closing);
                    sb.Insert(i, tag); i += tag.Length;
                }
            }
            switch (sb[i])
            {
                case '&': sb.Insert(i + 1, "amp;"); i += 4; break;
                case '<': sb.Insert(i, "&lt"); sb[i += 3] = ';'; break;
                case '>': sb.Insert(i, "&gt"); sb[i += 3] = ';'; break;
                case '"': sb.Insert(i, "&quot"); sb[i += 5] = ';'; break;
            }
        }
        return sb.ToString();
    }

    private static readonly Dictionary<MessageEntityType, string> EntityToTag = new()
    {
        [MessageEntityType.Bold] = "b",
        [MessageEntityType.Italic] = "i",
        [MessageEntityType.Code] = "code",
        [MessageEntityType.Pre] = "pre",
        [MessageEntityType.TextLink] = "a",
        [MessageEntityType.TextMention] = "a",
        [MessageEntityType.Underline] = "u",
        [MessageEntityType.Strikethrough] = "s",
        [MessageEntityType.Spoiler] = "tg-spoiler",
        [MessageEntityType.CustomEmoji] = "tg-emoji",
        [MessageEntityType.Blockquote] = "blockquote",
        [MessageEntityType.ExpandableBlockquote] = "blockquote",
        [MessageEntityType.DateTime] = "tg-time",
    };

    /// <summary>Replace special HTML characters with their &amp;xx; equivalent</summary>
    /// <param name="text">The text to make HTML-safe</param>
    /// <returns>The HTML-safe text (may return null if input is null)</returns>
    [return: NotNullIfNotNull(nameof(text))]
    public static string? Escape(string? text)
        => text?.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    /// <summary>Calculate the length of the plain text (excluding the &lt;tags&gt;) from the HTML text</summary>
    /// <param name="html">HTML text</param>
    /// <returns>Number of Unicode characters (HTML &amp;entities; are counted as 1)</returns>
    public static int PlainLength(string html)
    {
        int len = 0;
        for (int i = 0; i < html.Length; i++)
        {
            char c = html[i];
            if (c == '<')
            {
                int end = html.IndexOf('>', i + 1);
                if (end >= 0) { i = end; continue; }
            }
            else if (c == '&')
            {
                int end = html.IndexOf(';', i + 1);
                if (end >= 0) i = end;
            }
            else if (char.IsLowSurrogate(c))
                continue;
            len++;
        }
        return len;
    }

    /// <summary>Convert the HTML text to plain text (excluding the &lt;tags&gt;)</summary>
    /// <param name="html">HTML text</param>
    /// <returns>Plain text (only &amp;lt; &amp;gt; &amp;amp; &amp;quot; entities are converted)</returns>
    public static string ToPlain(string html)
    {
        var sb = new StringBuilder(html.Length);
        var span = html.AsSpan();
        int index;
        while ((index = span.IndexOfAny('&', '<')) != -1)
        {
            sb.Append(span[..index]);
            var c = span[index];
            span = span[(index + 1)..];
            c = c == '<' ? '>' : ';';
            index = span.IndexOf(c);
            if (index < 0) { span = default; break; }
            if (c == ';')
                if (index == 2 && span[0] == 'l' && span[1] == 't') sb.Append('<');
                else if (index == 2 && span[0] == 'g' && span[1] == 't') sb.Append('>');
                else if (index == 3 && span[0] == 'a' && span[1] == 'm' && span[2] == 'p') sb.Append('&');
                else if (index == 4 && span[0] == 'q' && span[1] == 'u' && span[2] == 'o' && span[3] == 't') sb.Append('"');
                else sb.Append('&').Append(span[..(index + 1)]);
            span = span[(index + 1)..];
        }
        sb.Append(span);
        return sb.ToString();
    }

    /// <summary>Truncate the HTML text to the specified number of plain-text characters</summary>
    /// <param name="html">HTML text</param>
    /// <param name="count">Target count of Unicode characters (including the suffix)</param>
    /// <param name="suffix">Suffix to append if a truncation was done</param>
    /// <returns>The HTML eventually truncated</returns>
    public static string Truncate(string html, int count, string suffix = "…")
    {
        int len = html.Length;
        if (len <= count) return html;
        if (count - suffix.Length < 0) throw new ArgumentException("Invalid count", nameof(count));
        var closingTags = new StringBuilder();
        int index = 0, truncIndex = -1, truncClosing = -1;
        for (; index < len; index++)
        {
            var c = html[index];
            if (c == '<')
            {
                int end = html.IndexOf('>', index + 1);
                if (html[index + 1] == '/')
                {
                    int idx = 3;
                    while (closingTags[idx++] != '>') { }
                    if (truncClosing < 0 || closingTags.Length > truncClosing) closingTags.Remove(0, idx);
                }
                else if (html[end - 1] != '/')
                {
                    if (count == 0) break;
                    int gap = html.IndexOf(' ', index + 2, end - index - 2);
                    var tag = html.AsSpan()[(index == 0 ? 0 : index - 1)..(gap < 0 ? end + 1 : gap + 1)];
                    closingTags.Insert(0, tag);
                    closingTags[tag.Length - 1] = '>';
                    if (index == 0) closingTags.Insert(0, '<');
                    else closingTags[0] = '<';
                    closingTags[1] = '/';
                }
                index = end;
                continue;
            }
            else if (char.IsLowSurrogate(c)) // surrogate pairs are counted as 1
                continue;
            if (count == 0) break;
            if (count == suffix.Length) (truncIndex, truncClosing) = (index, closingTags.Length);
            if (c == '&' && index + 1 < len && html[index + 1] is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '#')
            {
                int end = html.IndexOf(';', index + 1);
                if (end > 0 && end - index < 10) index = end;
            }
            count--;
        }
        return index == len ? html : html[..(truncIndex < 0 ? index : truncIndex)] + suffix +
            (truncClosing < 0 ? closingTags.ToString() : closingTags.ToString(closingTags.Length - truncClosing, truncClosing));
    }

#if NET6_0_OR_GREATER
    static (ReplyMarkup?, List<IAlbumInputMedia>?, LinkPreviewOptions?) PrepareHtml(IList<Stream>? streams, ref string html)
    {
        var span = html.AsSpan().Trim();
        ReplyMarkup? replyMarkup = null;
        if (span.EndsWith("</keyboard>", StringComparison.OrdinalIgnoreCase))
        {
            var index = span.LastIndexOf("<keyboard", StringComparison.OrdinalIgnoreCase);
            if (index < 0) throw new FormatException("Invalid <keyboard> tag");
            replyMarkup = ParseHtmlKeyboard(span[(index + 9)..^11].Trim());
            span = span[..index].TrimEnd();
        }
        List<IAlbumInputMedia>? media = null;
        bool captionAbove = false;
        InputMedia? im = null;
        while (!span.IsEmpty)
        {
            int iImg = span.IndexOf("<img ", StringComparison.OrdinalIgnoreCase);
            int iVid = span.IndexOf("<video ", StringComparison.OrdinalIgnoreCase);
            int iFile = span.IndexOf("<file ", StringComparison.OrdinalIgnoreCase);
            int index = (uint)iImg < (uint)iVid ? (uint)iImg < (uint)iFile ? iImg : iFile : (uint)iVid < (uint)iFile ? iVid : iFile;
            //static readonly SearchValues<string> SpecialHtmlTags = SearchValues.Create(["<img ", "<video ", "<file "], StringComparison.OrdinalIgnoreCase);
            //var index = span.IndexOfAny(SpecialHtmlTags);
            if (index < 0)
            {
                if (im is not null)
                    if (im.Caption == null)
                    {
                        im.Caption = Truncate(span.ToString(), 1024);
                        im.ParseMode = ParseMode.Html;
                    }
                    else
                        im.Caption = Truncate($"{im.Caption}\n\n{span}", 1024);
                break;
            }
            var caption = span[..index].Trim();
            if (caption.Length > 0)
                if (im is { Caption: null })
                {
                    im.Caption = Truncate(caption.ToString(), 1024);
                    im.ParseMode = ParseMode.Html;
                    caption = default;
                }
                else
                    captionAbove = true;
            span = span[index..].TrimStart();
            if (index == iImg)
            {
                span = span[5..];
                CheckHtmlArg(ref span, "src=\"", out var src);
                var imp = new InputMediaPhoto(ParseInputFile(src, streams));
                if (captionAbove) imp.ShowCaptionAboveMedia = true;
                if (CheckHtmlArg(ref span, "spoiler", out _)) imp.HasSpoiler = true;
                if (CheckHtmlArg(ref span, "tg-spoiler", out _)) imp.HasSpoiler = true;
                im = imp;
            }
            else if (index == iVid)
            {
                span = span[7..];
                CheckHtmlArg(ref span, "src=\"", out var src);
                var imv = new InputMediaVideo(ParseInputFile(src, streams)) { SupportsStreaming = true };
                if (captionAbove) imv.ShowCaptionAboveMedia = true;
                if (CheckHtmlArg(ref span, "spoiler", out _)) imv.HasSpoiler = true;
                if (CheckHtmlArg(ref span, "tg-spoiler", out _)) imv.HasSpoiler = true;
                im = imv;
            }
            else
            {
                span = span[6..];
                CheckHtmlArg(ref span, "src=\"", out var src);
                im = new InputMediaDocument(ParseInputFile(src, streams));
            }
            if (caption.Length > 0)
            {
                im.Caption = Truncate(caption.ToString(), 1024);
                im.ParseMode = ParseMode.Html;
            }
            (media ??= []).Add((IAlbumInputMedia)im);
            index = span.IndexOf('>');
            if (index < 0) throw new FormatException("Malformed tag: missing '>'");
            span = span[(index + 1)..].TrimStart();
        }

        if (media == null)
        {
            LinkPreviewOptions? linkPreviewOptions = null;
            var index = span.LastIndexOf("<preview ", StringComparison.OrdinalIgnoreCase);
            if (index >= 0)
            {
                linkPreviewOptions = new();
                var preview = span[(index + 8)..].TrimStart();
                span = span[..index].TrimEnd();
                if (preview.StartsWith("disable", StringComparison.OrdinalIgnoreCase))
                    linkPreviewOptions.IsDisabled = true;
                else
                {
                    if (CheckHtmlArg(ref preview, "url=\"", out var url)) linkPreviewOptions.Url = url;
                    if (CheckHtmlArg(ref preview, "small", out _)) linkPreviewOptions.PreferSmallMedia = true;
                    if (CheckHtmlArg(ref preview, "large", out _)) linkPreviewOptions.PreferLargeMedia = true;
                    if (CheckHtmlArg(ref preview, "above", out _)) linkPreviewOptions.ShowAboveText = true;
                }
            }
            html = Truncate(span.Trim().ToString(), 4095);
            return (replyMarkup, null, linkPreviewOptions);
        }
        return (replyMarkup, media, null);

        static InputFile ParseInputFile(ReadOnlySpan<char> urlOrFileId, IList<Stream>? streams)
        {
            if (streams != null)
            {
                var span = urlOrFileId;
                if (span.StartsWith("stream:", StringComparison.OrdinalIgnoreCase))
                {
                    if (span.Length > 9 && span[7] == '/' && span[8] == '/') span = span[9..];
                    else span = span[7..];
                }
                if (int.TryParse(span, System.Globalization.NumberStyles.None, provider: null, out var streamId)
                    && streamId >= 0 && streamId < streams.Count)
                    return streams[streamId];
                foreach (var stream in streams)
                    if (stream is FileStream fs && Path.GetFileName(fs.Name) is { } filename && span.Equals(filename, StringComparison.OrdinalIgnoreCase))
                        return InputFile.FromStream(stream, filename);
            }
            else if (urlOrFileId.StartsWith("tg://", StringComparison.OrdinalIgnoreCase) && urlOrFileId.IndexOf("?file_id=", StringComparison.OrdinalIgnoreCase) is int fid && fid > 0)
                return urlOrFileId[(fid + 9)..].ToString();
            return urlOrFileId.ToString();
        }
    }

    /// <summary>
    /// All-in-one helper method to send messages from HTML string with optional (multiple) media and keyboard attached.
    /// <para>Media caption can be placed above or below their tag</para>
    /// </summary>
    /// <param name="botClient">An instance of <see cref="ITelegramBotClient"/></param>
    /// <param name="chatId">Unique identifier for the target chat or username of the target channel (in the format <c>@channelusername</c>)</param>
    /// <param name="html">The message in Html, with optional &lt;img&gt;, &lt;video&gt;, &lt;file&gt; tags for media, &lt;preview&gt; for text, and inline/reply &lt;keyboard&gt;</param>
    /// <param name="replyParameters">Description of the message to reply to</param>
    /// <param name="messageThreadId">Unique identifier for the target message thread (topic) of the forum; for forum supergroups only</param>
    /// <param name="protectContent">Protects the contents of the sent messages from forwarding and saving</param>
    /// <param name="businessConnectionId">Unique identifier of the business connection on behalf of which the message will be sent</param>
    /// <param name="ephemeralMessageParameters">An object containing the parameters of the ephemeral message to send</param>
    /// <param name="streams">Streams for uploaded media, can be referenced as src="<c>stream://N</c>" or <c>stream:N</c> or just <c>N</c><para/>N being the indice in the streams list (starting with 0), or the filename for <c>FileStream</c>s</param>
    /// <returns>Array of the sent <see cref="Message"/>s</returns>
    /// <exception cref="FormatException">Malformed HTML</exception>
    public static async Task<Message[]> SendHtml(this ITelegramBotClient botClient, ChatId chatId, string html,
        ReplyParameters? replyParameters = null, int? messageThreadId = null, bool protectContent = false, string? businessConnectionId = null, EphemeralMessageParameters? ephemeralMessageParameters = null, IList<Stream>? streams = null)
    {
        var (replyMarkup, media, linkPreviewOptions) = PrepareHtml(streams, ref html);
        if (media == null)
        {
            return [await botClient.SendMessage(chatId, html, ParseMode.Html, replyParameters,
                replyMarkup, linkPreviewOptions: linkPreviewOptions, messageThreadId: messageThreadId, protectContent: protectContent,
                businessConnectionId: businessConnectionId, ephemeralMessageParameters: ephemeralMessageParameters).ConfigureAwait(false)];
        }
        if (media.Count > 1)
            if (replyMarkup != null)
                throw new FormatException("Cannot use keyboard with media group");
            else
                return await botClient.SendMediaGroup(chatId, media, replyParameters, messageThreadId, protectContent: protectContent,
                    businessConnectionId: businessConnectionId).ConfigureAwait(false);
        return [media[0] switch
        {
            InputMediaPhoto p => await botClient.SendPhoto(chatId, p.Media, p.Caption, ParseMode.Html, replyParameters, replyMarkup,
                messageThreadId: messageThreadId, showCaptionAboveMedia: p.ShowCaptionAboveMedia, hasSpoiler: p.HasSpoiler,
                protectContent: protectContent, businessConnectionId: businessConnectionId, ephemeralMessageParameters: ephemeralMessageParameters).ConfigureAwait(false),
            InputMediaVideo v => await botClient.SendVideo(chatId, v.Media, v.Caption, ParseMode.Html, replyParameters, replyMarkup,
                messageThreadId: messageThreadId, showCaptionAboveMedia: v.ShowCaptionAboveMedia, hasSpoiler: v.HasSpoiler, supportsStreaming: v.SupportsStreaming,
                protectContent: protectContent, businessConnectionId: businessConnectionId, ephemeralMessageParameters: ephemeralMessageParameters).ConfigureAwait(false),
            InputMediaDocument d => await botClient.SendDocument(chatId, d.Media, d.Caption, ParseMode.Html, replyParameters, replyMarkup,
                messageThreadId: messageThreadId, protectContent: protectContent, businessConnectionId: businessConnectionId, ephemeralMessageParameters: ephemeralMessageParameters).ConfigureAwait(false),
            _ => throw new FormatException("Unsupported media type")
        }];
    }

    /// <summary>
    /// Helper method to edit a single message via an HTML string with optional (single) media and inline keyboard attached.
    /// </summary>
    /// <param name="botClient">An instance of <see cref="ITelegramBotClient"/></param>
    /// <param name="chatId">Unique identifier for the target chat or username of the target channel (in the format <c>@channelusername</c>)</param>
    /// <param name="messageId">Identifier of the message to edit</param>
    /// <param name="html">The message in Html, with optional &lt;img&gt;, &lt;video&gt;, &lt;file&gt; tags for media, &lt;preview&gt; for text, and inline/reply &lt;keyboard&gt;</param>
    /// <param name="businessConnectionId">Unique identifier of the business connection on behalf of which the message will be sent</param>
    /// <param name="stream">Stream for uploaded media, can be referenced as src="<c>stream://N</c>" or <c>stream:N</c> or just <c>N</c><para/>N being 0 (zero), or the filename for <c>FileStream</c>s</param>
    /// <returns>The modified <see cref="Message"/></returns>
    /// <remarks>A media message cannot be converted to a text-only message. But the opposite is possible</remarks>
    /// <exception cref="FormatException">Malformed or incompatible HTML</exception>
    public static async Task<Message> EditHtml(this ITelegramBotClient botClient, ChatId chatId, int messageId, string html,
        string? businessConnectionId = null, Stream? stream = null)
        => (await EditHtml(botClient, chatId, [messageId], html, businessConnectionId, stream == null ? null : [stream]).ConfigureAwait(false))[0];

    /// <summary>
    /// Helper method to edit media group messages via an HTML string with optional (multiple) media.
    /// <br/>Inline keyboard cannot be attached to media group.
    /// <para>Number of media must match the number of <paramref name="messageIds"/></para>
    /// </summary>
    /// <param name="botClient">An instance of <see cref="ITelegramBotClient"/></param>
    /// <param name="chatId">Unique identifier for the target chat or username of the target channel (in the format <c>@channelusername</c>)</param>
    /// <param name="messageIds">Identifiers of the messages to edit (used to edit a media group)</param>
    /// <param name="html">The message in Html, with optional &lt;img&gt;, &lt;video&gt;, &lt;file&gt; tags for media, &lt;preview&gt; for text, and inline/reply &lt;keyboard&gt;</param>
    /// <param name="businessConnectionId">Unique identifier of the business connection on behalf of which the message will be sent</param>
    /// <param name="streams">Streams for uploaded media, can be referenced as src="<c>stream://N</c>" or <c>stream:N</c> or just <c>N</c><para/>N being the indice in the streams list (starting with 0), or the filename for <c>FileStream</c>s</param>
    /// <returns>Array of the modified <see cref="Message"/>s</returns>
    /// <remarks>Some (mix of) media types are unsupported by Telegram in a media group</remarks>
    /// <exception cref="FormatException">Malformed or incompatible HTML</exception>
    public static async Task<Message[]> EditHtml(this ITelegramBotClient botClient, ChatId chatId, IList<int> messageIds, string html,
        string? businessConnectionId = null, IList<Stream>? streams = null)
    {
        var (rm, media, linkPreviewOptions) = PrepareHtml(streams, ref html);
        var replyMarkup = rm as InlineKeyboardMarkup;
        if (rm != null && replyMarkup == null) throw new FormatException("Only Inline Keyboard is allowed in EditHtml");
        int msgCount = media?.Count ?? 1;
        if (msgCount != messageIds.Count) throw new FormatException($"Media group size mismatch ({msgCount}/{messageIds.Count})");
        if (media == null)
        {
            return [await botClient.EditMessageText(chatId, messageIds[0], html, ParseMode.Html,
                replyMarkup, linkPreviewOptions: linkPreviewOptions, businessConnectionId: businessConnectionId).ConfigureAwait(false)];
        }
        var tasks = new Task<Message>[msgCount];
        for (int i = 0; i < msgCount; i++)
        {
            tasks[i] = botClient.EditMessageMedia(chatId, messageIds[i], (InputMedia)media[i], replyMarkup, businessConnectionId);
            replyMarkup = null;
        }
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <summary>
    /// Helper method to edit an inline message via an HTML string with optional (single) media and inline keyboard attached.
    /// </summary>
    /// <param name="botClient">An instance of <see cref="ITelegramBotClient"/></param>
    /// <param name="inlineMessageId">Identifier of the inline message</param>
    /// <param name="html">The message in Html, with optional &lt;img&gt;, &lt;video&gt;, &lt;file&gt; tags for media, &lt;preview&gt; for text, and inline/reply &lt;keyboard&gt;</param>
    /// <param name="businessConnectionId">Unique identifier of the business connection on behalf of which the message will be sent</param>
    /// <param name="stream">Stream for uploaded media, can be referenced as src="<c>stream://N</c>" or <c>stream:N</c> or just <c>N</c><para/>N being 0 (zero), or the filename for <c>FileStream</c>s</param>
    /// <remarks>A media message cannot be converted to a text-only message. But the opposite is possible</remarks>
    /// <exception cref="FormatException">Malformed or incompatible HTML</exception>
    public static async Task EditHtmlInline(this ITelegramBotClient botClient, string inlineMessageId, string html,
        string? businessConnectionId = null, Stream? stream = null)
    {
        var (rm, media, linkPreviewOptions) = PrepareHtml(stream == null ? null : [stream], ref html);
        var replyMarkup = rm as InlineKeyboardMarkup;
        if (rm != null && replyMarkup == null) throw new FormatException("Only Inline Keyboard is allowed in EditHtml");
        if (media?.Count > 1) throw new FormatException("Inline message cannot be turned to a media group");
        if (media == null)
            await botClient.EditMessageText(inlineMessageId, html, ParseMode.Html,
                        replyMarkup, linkPreviewOptions: linkPreviewOptions, businessConnectionId: businessConnectionId).ConfigureAwait(false);
        else
            await botClient.EditMessageMedia(inlineMessageId, (InputMedia)media[0], replyMarkup, businessConnectionId).ConfigureAwait(false);
    }

    [Flags] enum SwitchInlineTarget { User, Bot, Group, Channel }
    private static ReplyMarkup ParseHtmlKeyboard(ReadOnlySpan<char> keyboard)
    {
        if (CheckHtmlArg(ref keyboard, "reply_remove", out _)) return new ReplyKeyboardRemove();
        if (CheckHtmlArg(ref keyboard, "reply_force=\"", out var placeholder)) return new ForceReplyMarkup { InputFieldPlaceholder = placeholder };
        var isReply = CheckHtmlArg(ref keyboard, "reply", out _);
        var forceReply = CheckHtmlArg(ref keyboard, "force_reply", out _);
        ReplyKeyboardMarkup? reply = isReply ? new(resizeKeyboard: true) { ForceReply = forceReply } : null;
        InlineKeyboardMarkup? inline = isReply ? null : new() { ForceReply = forceReply };
        keyboard = keyboard[(keyboard.IndexOf('>') + 1)..].Trim();
        while (keyboard.Length != 0 && keyboard[0] == '<')
        {
            if (keyboard.StartsWith("<row>", StringComparison.OrdinalIgnoreCase))
                if (inline != null) inline.AddNewRow(); else reply!.AddNewRow();
            else if (keyboard.StartsWith("</row>", StringComparison.OrdinalIgnoreCase)) { }
            else if (CheckHtmlArg(ref keyboard, "<button text=\"", out var text))
            {
                IKeyboardButton button;
                if (inline != null)
                {
                    InlineKeyboardButton ikb;
                    if (CheckHtmlArg(ref keyboard, "url=\"", out var url))
                        inline.AddButton(ikb = InlineKeyboardButton.WithUrl(text, url));
                    else if (CheckHtmlArg(ref keyboard, "callback=\"", out var data))
                        inline.AddButton(ikb = InlineKeyboardButton.WithCallbackData(text, data));
                    else if (CheckHtmlArg(ref keyboard, "app=\"", out var app))
                        inline.AddButton(ikb = InlineKeyboardButton.WithWebApp(text, app));
                    else if (CheckHtmlArg(ref keyboard, "copy=\"", out var copy))
                        inline.AddButton(ikb = InlineKeyboardButton.WithCopyText(text, copy));
                    else if (CheckHtmlArg(ref keyboard, "switch_inline=\"", out var query))
                        if (CheckHtmlArg(ref keyboard, "target=\"", out var target))
                            if (Enum.TryParse<SwitchInlineTarget>(target, ignoreCase: true, out var targets))
                                inline.AddButton(ikb = InlineKeyboardButton.WithSwitchInlineQueryChosenChat(text, new()
                                {
                                    Query = query,
                                    AllowUserChats = targets.HasFlag(SwitchInlineTarget.User),
                                    AllowBotChats = targets.HasFlag(SwitchInlineTarget.Bot),
                                    AllowGroupChats = targets.HasFlag(SwitchInlineTarget.Group),
                                    AllowChannelChats = targets.HasFlag(SwitchInlineTarget.Channel),
                                }));
                            else
                                inline.AddButton(ikb = InlineKeyboardButton.WithSwitchInlineQuery(text, query));
                        else
                            inline.AddButton(ikb = InlineKeyboardButton.WithSwitchInlineQueryCurrentChat(text, query));
                    else if (CheckHtmlArg(ref keyboard, "disabled", out _))
                        inline.AddButton(ikb = InlineKeyboardButton.WithDisabled(text));
                    else
                        throw new FormatException("Unrecognized inline <button> type");
                    button = ikb;
                }
                else if (reply != null)
                {
                    KeyboardButton kb;
                    if (CheckHtmlArg(ref keyboard, "request_contact", out _))
                        reply.AddButton(kb = KeyboardButton.WithRequestContact(text));
                    else if (CheckHtmlArg(ref keyboard, "request_location", out _))
                        reply.AddButton(kb = KeyboardButton.WithRequestLocation(text));
                    else if (CheckHtmlArg(ref keyboard, "request_poll=\"", out var pollType))
                        reply.AddButton(kb = KeyboardButton.WithRequestPoll(text, pollType is "" or "any" ? (PollType?)null : Enum.Parse<PollType>(pollType, ignoreCase: true)));
                    //TO-DO: support request_users and request_chat?
                    else if (CheckHtmlArg(ref keyboard, "app=\"", out var app))
                        reply.AddButton(kb = KeyboardButton.WithWebApp(text, app));
                    else
                        reply.AddButton(kb = new KeyboardButton(text));
                    button = kb;
                }
                else
                    throw new FormatException("Invalid keyboard");
                while (true)
                {
                    if (CheckHtmlArg(ref keyboard, "style=\"", out var style))
                        button.Style = Enum.Parse<KeyboardButtonStyle>(style, ignoreCase: true);
                    else if (CheckHtmlArg(ref keyboard, "icon=\"", out var emojiId))
                        button.IconCustomEmojiId = emojiId;
                    else
                        break;
                }
            }
            keyboard = keyboard[(keyboard.IndexOf('>') + 1)..].Trim();
        }
        return isReply ? reply! : inline!;
    }

    private static bool CheckHtmlArg(ref ReadOnlySpan<char> kb, string match, [NotNullWhen(true)] out string? arg)
    {
        if (!kb.StartsWith(match, StringComparison.OrdinalIgnoreCase)) { arg = null; return false; }
        kb = kb[match.Length..];
        if (match[^1] != '"') { kb = kb.TrimStart(); arg = ""; return true; }
        var end = kb.IndexOf('"');
        if (end < 0) throw new FormatException("Quote missing in <button> tag");
        arg = kb[..end].ToString().Replace("&quot;", "\"").Replace("&gt;", ">").Replace("&lt;", "<").Replace("&amp;", "&");
        kb = kb[(end + 1)..].TrimStart();
        return true;
    }

    /// <summary>Generate HTML text (for use with SendHtml method) from the Message Text or Caption</summary>
    /// <param name="msg">The message</param>
    /// <param name="withMedia">Include img/video/file tag with file_id for the message media (if any)</param>
    /// <param name="withPreview">Include the link preview tag for the message (if any)</param>
    /// <param name="withKeyboard">Include the tags for the inline keyboard markup (if any)</param>
    public static string? ToHtml(this Message msg, bool withMedia, bool withPreview = true, bool withKeyboard = false)
    {
        var html = msg.ToHtml();
        if (withMedia)
        {
            var media = msg switch
            {
                { Photo: { } photo } => $"<img src=\"{photo[^1].FileId}\"{(msg.HasMediaSpoiler ? " tg-spoiler>" : ">")}",
                { Video: { } video } => $"<video src=\"{video.FileId}\"{(msg.HasMediaSpoiler ? " tg-spoiler>" : ">")}",
                { Animation: { } animation } => $"<video src=\"{animation.FileId}\"{(msg.HasMediaSpoiler ? " tg-spoiler>" : ">")}",
                { Document: { } document } => $"<file src=\"{document.FileId}\">",
                { Sticker: { } sticker } => $"<file src=\"{sticker.FileId}\">",
                { Audio: { } audio } => $"<file src=\"{audio.FileId}\">",
                { Voice: { } voice } => $"<file src=\"{voice.FileId}\">",
                { VideoNote: { } videoNote } => $"<file src=\"{videoNote.FileId}\">",
                _ => null
            };
            if (media != null) html = html == null ? media : msg.ShowCaptionAboveMedia ? $"{html}\n{media}" : $"{media}\n{html}";
        }
        if (withPreview && msg.LinkPreviewOptions is { } lpo)
            if (lpo.IsDisabled)
                html = $"{html}\n<preview disable>";
            else
                html = $"{html}\n<preview url=\"{Escape(lpo.Url)}\"{(lpo.PreferSmallMedia ? " small" : lpo.PreferLargeMedia ? " large" : "")}{(lpo.ShowAboveText ? " above>" : ">")}";
        if (withKeyboard && msg.ReplyMarkup is { } ikm)
        {
            var keyboard = string.Join("\n<row>", ikm.InlineKeyboard.Select(row => string.Concat(row.Select(btn =>
                $"\n<button text=\"{Escape(btn.Text)}\"{btn switch
                {
                    { Url: { } } => $" url=\"{Escape(btn.Url)}\" />",
                    { CallbackData: { } } => $" callback=\"{Escape(btn.CallbackData)}\" />",
                    { WebApp: { } } => $" app=\"{Escape(btn.WebApp.Url)}\" />",
                    { CopyText: { } } => $" copy=\"{Escape(btn.CopyText)}\" />",
                    { SwitchInlineQuery: { } } => $" switch_inline=\"{Escape(btn.SwitchInlineQuery)}\" target=\"*\" />",
                    { SwitchInlineQueryCurrentChat: { } } => $" switch_inline=\"{Escape(btn.SwitchInlineQueryCurrentChat)}\" />",
                    { SwitchInlineQueryChosenChat: { } siqcc } => $" switch_inline=\"{Escape(siqcc.Query)}\" target=\"{string.Join(',', new[]
                        { (siqcc.AllowUserChats, "user"), (siqcc.AllowBotChats, "bot"), (siqcc.AllowGroupChats, "group"), (siqcc.AllowChannelChats, "channel")
                        }.Where(t => t.Item1).Select(t => t.Item2))}\" />",
                    { Disabled: { } } => " disabled />",
                    _ => "/>"
                }}"))));
            html = $"{html}\n<keyboard{(ikm.ForceReply ? " force_reply" : "")}>{keyboard}\n</keyboard>";
        }
        return html;
    }

    /// <summary>Generate HTML and Media list from the given Rich Message</summary>
    /// <param name="msg">The message containing a rich message to convert</param>
    /// <returns>The InputRichMessage structure for this rich message (usable with <see cref="TelegramBotClientExtensions.SendRichMessage">SendRichMessage</see>),
    /// or <see langword="null"/> if message is not a Rich Message</returns>
    public static InputRichMessage? ToInputRichMessage(this Message? msg) => msg?.RichMessage?.ToInputRichMessage();

    /// <summary>Generate HTML and Media list from the given Rich Message</summary>
    /// <param name="richMsg">The rich message to convert</param>
    /// <returns>The InputRichMessage structure for this rich message (usable with <see cref="TelegramBotClientExtensions.SendRichMessage">SendRichMessage</see>)</returns>
    public static InputRichMessage ToInputRichMessage(this RichMessage richMsg)
    {
        var result = ToInputRichMessage(richMsg.ToHtml());
        result.IsRtl = richMsg.IsRtl;
        return result;
    }

    /// <summary>Generate valid HTML and Media list from HTML obtained via <see cref="ToHtml(RichMessage?)">msg.RichMessage.ToHtml()</see> or <see cref="ToHtml(RichBlock)">richBlock.ToHtml()</see></summary>
    /// <param name="html">The HTML to parse and convert (can contain <c>?file_id=</c> references)</param>
    /// <returns>The InputRichMessage structure (whose HTML contains <c>?id=</c> instead of <c>?file_id=</c> references)</returns>
    public static InputRichMessage ToInputRichMessage(string html)
    {
        List<InputRichMessageMedia>? files = null;
        for (int index = -1; (index = html.IndexOf("?file_id=", index + 1, StringComparison.Ordinal)) > 16;)
        {
            int slash = html.LastIndexOf('/', index, 10);
            if (slash < 14 || string.Compare(html, slash - 10, " src=\"tg://", 0, 11, StringComparison.Ordinal) != 0) continue;
            var type = html[(slash + 1)..index];
            if (type is not "photo" and not "video" and not "document" and not "audio") continue;
            var end = html.IndexOf('"', index + 9);
            if (end < 0) continue;
            var fileId = html[(index + 9)..end];
            //try { FromBase64(fileId); } catch (Exception) { continue; }
            files ??= [];
            var newId = $"file{files.Count}";
            if (type is "photo") files.Add(new InputRichMessageMedia { Id = newId, Media = new InputMediaPhoto(fileId) });
            else if (type is "video") files.Add(new InputRichMessageMedia { Id = newId, Media = new InputMediaVideo(fileId) });
            else if (type is "document") files.Add(new InputRichMessageMedia { Id = newId, Media = new InputMediaDocument(fileId) });
            else if (type is "audio") files.Add(new InputRichMessageMedia { Id = newId, Media = new InputMediaAudio(fileId) });
            html = $"{html[..(index + 1)]}id={newId}{html[end..]}";
        }
        return new InputRichMessage { Html = html, Media = files?.ToArray() };
    }

    /// <summary>Generate HTML from the given Rich Message</summary>
    /// <param name="richMsg">The rich message to convert</param>
    /// <returns>The HTML for this rich message, or <see langword="null"/> if <paramref name="richMsg"/> is <see langword="null"/></returns>
    /// <remarks>HTML may contain <c>?file_id=</c> references that are only supported by <see cref="ToInputRichMessage(string)"/>.</remarks>
    [return: NotNullIfNotNull(nameof(richMsg))]
    public static string? ToHtml(this RichMessage? richMsg) => richMsg?.Blocks.ToHtml();

    /// <summary>Generate HTML from the given Rich Message Block</summary>
    /// <param name="block">The rich message block to convert</param>
    public static string ToHtml(this RichBlock block) => ToHtml([block]);

    /// <summary>Generate HTML from the given Rich Message Blocks</summary>
    /// <param name="blocks">The rich message blocks to convert</param>
    public static string ToHtml(this RichBlock[] blocks)
    {
        var sb = new StringBuilder();
        sb.AppendRich(blocks);
        return sb.ToString();
    }

    static StringBuilder AppendRich(this StringBuilder sb, RichBlock[] blocks)
    {
        foreach (var block in blocks)
            sb.AppendRich(block);
        return sb;
    }

    static StringBuilder AppendRich(this StringBuilder sb, RichBlock block)
    {
        switch (block)
        {
            case RichBlockParagraph rb: sb.Append("<p>").AppendRich(rb.Text).Append("</p>\n"); break;
            case RichBlockSectionHeading rb: sb.Append("<h").Append(rb.Size).Append('>').AppendRich(rb.Text).Append("</h").Append(rb.Size).Append(">\n"); break;
            case RichBlockFooter rb: sb.Append("<footer>").AppendRich(rb.Text).Append("</footer>\n"); break;
            case RichBlockThinking rb: sb.Append("<tg-thinking>").AppendRich(rb.Text).Append("</tg-thinking>\n"); break;
            case RichBlockDivider: sb.Append("<hr/>\n"); break;
            case RichBlockPreformatted rb:
                sb.Append("<pre>");
                if (rb.Language != null) sb.Append("<code class=\"language-").AppendHtml(rb.Language).Append("\">");
                sb.AppendRich(rb.Text, escapeLF: false);
                if (rb.Language != null) sb.Append("</code>");
                sb.Append("</pre>\n");
                break;
            case RichBlockBlockQuotation rb:
                sb.Append("<blockquote>").AppendRich(rb.Blocks);
                if (rb.Credit != null) sb.Append("<cite>").AppendRich(rb.Credit).Append("</cite>");
                else if (sb[^1] == '\n') sb.Length--;
                sb.Append("</blockquote>\n");
                break;
            case RichBlockExpandableBlockQuotation rb:
                sb.Append("<blockquote expandable>").AppendRich(rb.Blocks);
                if (rb.Credit != null) sb.Append("<cite>").AppendRich(rb.Credit).Append("</cite>");
                else if (sb[^1] == '\n') sb.Length--;
                sb.Append("</blockquote>\n");
                break;
            case RichBlockPullQuotation rb:
                sb.Append("<aside>").AppendRich(rb.Text);
                if (rb.Credit != null) sb.Append("<cite>").AppendRich(rb.Credit).Append("</cite>");
                sb.Append("</aside>\n");
                break;
            case RichBlockCollage rb: sb.Append("<tg-collage>\n").AppendRich(rb.Blocks).AppendRich(rb.Caption).Append("</tg-collage>\n"); break;
            case RichBlockSlideshow rb: sb.Append("<tg-slideshow>\n").AppendRich(rb.Blocks).AppendRich(rb.Caption).Append("</tg-slideshow>\n"); break;
            case RichBlockDetails rb:
                sb.Append("<details");
                if (rb.IsOpen) sb.Append(" open");
                sb.Append("><summary>").AppendRich(rb.Summary).Append("</summary>\n").AppendRich(rb.Blocks).Append("</details>\n");
                break;
            case RichBlockMathematicalExpression rb: sb.Append("<tg-math-block>").AppendHtml(rb.Expression).Append("</tg-math-block>\n"); break;
            case RichBlockAnchor rb: sb.Append("<a name=\"").AppendHtml(rb.Name).Append("\"></a>"); break;
            case RichBlockMap rb: sb.AppendMedia(FormattableString.Invariant($"<tg-map lat=\"{rb.Location.Latitude}\" long=\"{rb.Location.Longitude}\" zoom=\"{rb.Zoom}\" width=\"{rb.Width}\" height=\"{rb.Height}\""), rb.Caption); break;
            case RichBlockPhoto rb: sb.AppendMedia($"<img src=\"tg://photo?file_id={rb.Photo[^1].FileId}\"", rb.Caption, rb.HasSpoiler); break;
            case RichBlockVideo rb: sb.AppendMedia($"<video src=\"tg://video?file_id={rb.Video.FileId}\"", rb.Caption, rb.HasSpoiler); break;
            case RichBlockDocument rb: sb.AppendMedia($"<tg-document src=\"tg://document?file_id={rb.Document.FileId}\"", rb.Caption); break;
            case RichBlockAnimation rb: sb.AppendMedia($"<video src=\"tg://video?file_id={rb.Animation.FileId}\"", rb.Caption, rb.HasSpoiler); break;
            case RichBlockAudio rb: sb.AppendMedia($"<audio src=\"tg://audio?file_id={rb.Audio.FileId}\"", rb.Caption); break;
            case RichBlockVoiceNote rb: sb.AppendMedia($"<audio src=\"tg://audio?file_id={rb.VoiceNote.FileId}\"", rb.Caption); break;
            case RichBlockList rb:
                (int? value, string? type) = rb.Items.Length > 0 ? (rb.Items[0].Value, rb.Items[0].Type) : default;
                if (value == null) sb.Append("<ul>");
                else
                {
                    sb.Append("<ol");
                    if (type is not null and not "1") sb.Append(" type=\"").AppendHtml(type).Append('"');
                    if (value is not 1) sb.Append(" start=\"").Append(value).Append('"');
                    sb.Append('>');
                }
                foreach (var item in rb.Items)
                {
                    sb.Append("\n<li");
                    if (!string.Equals(item.Type, type, StringComparison.Ordinal)) sb.Append(" type=\"").AppendHtml(item.Type).Append('"');
                    if (item.Value != value) sb.Append(" value=\"").Append(value = item.Value).Append('"');
                    sb.Append('>');
                    if (item.HasCheckbox) sb.Append(item.IsChecked ? "<input type=\"checkbox\" checked>" : "<input type=\"checkbox\">");
                    sb.AppendRich(item.Blocks);
                    if (sb[^1] == '\n') sb.Length--;
                    sb.Append("</li>");
                    value++;
                }
                sb.Append(value == null ? "\n</ul>\n" : "\n</ol>\n");
                break;
            case RichBlockTable rb:
                sb.Append("<table");
                if (rb.IsBordered) sb.Append(" bordered");
                if (rb.IsStriped) sb.Append(" striped");
                if (rb.IsCompact) sb.Append(" compact");
                sb.Append('>');
                if (rb.Caption != null) sb.Append("<caption>").AppendRich(rb.Caption).Append("</caption>");
                sb.Append('\n');
                foreach (var row in rb.Cells)
                {
                    sb.Append("<tr>");
                    foreach (var cell in row)
                    {
                        sb.Append(cell.IsHeader ? "<th" : "<td");
                        if (cell.Colspan > 1) sb.Append(" colspan=\"").Append(cell.Colspan).Append('"');
                        if (cell.Rowspan > 1) sb.Append(" rowspan=\"").Append(cell.Rowspan).Append('"');
                        if (cell.Align != (cell.IsHeader ? RichBlockTableCellAlign.Center : RichBlockTableCellAlign.Left)) sb.Append(" align=\"").Append(cell.Align).Append('"');
                        if (cell.Valign != RichBlockTableCellValign.Middle) sb.Append(" valign=\"").Append(cell.Valign).Append('"');
                        sb.Append('>');
                        sb.AppendRich(cell.Text);
                        sb.Append(cell.IsHeader ? "</th>" : "</td>");
                    }
                    sb.Append("</tr>\n");
                }
                sb.Append("</table>\n");
                break;
            case RichBlockButtons rb:
                sb.Append("<tg-button-row");
                if (rb.Align != null) sb.Append(" align=\"").Append(rb.Align.Value.ToString().ToLowerInvariant()).Append('"');
                sb.Append(">\n");
                foreach (var btn in rb.Buttons)
                    sb.AppendRichBtn(btn);
                sb.Append("</tg-button-row>\n");
                break;
        }
        return sb;
    }

    static void AppendMedia(this StringBuilder sb, string tag, RichBlockCaption? caption, bool hasSpoiler = false)
    {
        if (caption != null) sb.Append("<figure>");
        sb.Append(tag);
        if (hasSpoiler) sb.Append(" tg-spoiler");
        sb.Append("/>");
        if (caption != null) sb.AppendRich(caption).Append("</figure>");
        sb.Append('\n');
    }

    static StringBuilder AppendRich(this StringBuilder sb, RichText? text, bool escapeLF = true)
    {
        switch (text)
        {
            case RichTextArray rt: foreach (var t in rt.Array) sb.AppendRich(t, escapeLF); break;
            case RichTextText rt: if (escapeLF) sb.AppendHtml(rt.Text); else sb.Append(Escape(rt.Text)); break;
            case RichTextBold rt: sb.Append("<b>").AppendRich(rt.Text).Append("</b>"); break;
            case RichTextItalic rt: sb.Append("<i>").AppendRich(rt.Text).Append("</i>"); break;
            case RichTextUnderline rt: sb.Append("<u>").AppendRich(rt.Text).Append("</u>"); break;
            case RichTextStrikethrough rt: sb.Append("<s>").AppendRich(rt.Text).Append("</s>"); break;
            case RichTextSpoiler rt: sb.Append("<tg-spoiler>").AppendRich(rt.Text).Append("</tg-spoiler>"); break;
            case RichTextSubscript rt: sb.Append("<sub>").AppendRich(rt.Text).Append("</sub>"); break;
            case RichTextSuperscript rt: sb.Append("<sup>").AppendRich(rt.Text).Append("</sup>"); break;
            case RichTextMarked rt: sb.Append("<mark>").AppendRich(rt.Text).Append("</mark>"); break;
            case RichTextCode rt: sb.Append("<code>").AppendRich(rt.Text).Append("</code>"); break;
            case RichTextDateTime rt:
                sb.Append("<tg-time unix=\"").Append(((DateTimeOffset)rt.UnixTime).ToUnixTimeSeconds()).Append('"');
                if (rt.DateTimeFormat is not null and not "") sb.Append(" format=\"").AppendHtml(rt.DateTimeFormat).Append('"');
                sb.Append('>').AppendRich(rt.Text).Append("</tg-time>");
                break;
            case RichTextCustomEmoji rt: sb.Append("<tg-emoji emoji-id=\"").Append(rt.CustomEmojiId).Append("\">").AppendHtml(rt.AlternativeText).Append("</tg-emoji>"); break;
            case RichTextMathematicalExpression rt: sb.Append("<tg-math>").AppendHtml(rt.Expression).Append("</tg-math>"); break;
            case RichTextBankCardNumber rt: sb.AppendRich(rt.Text); break;
            case RichTextTonAddress rt: sb.AppendRich(rt.Text); break;
            case RichTextMention rt: sb.AppendRich(rt.Text); break;
            case RichTextHashtag rt: sb.AppendRich(rt.Text); break;
            case RichTextCashtag rt: sb.AppendRich(rt.Text); break;
            case RichTextBotCommand rt: sb.AppendRich(rt.Text); break;
            case RichTextTextMention rt: sb.Append("<a href=\"tg://user?id=").Append(rt.User.Id).Append("\">").AppendRich(rt.Text).Append("</a>"); break;
            case RichTextUrl rt: sb.Append("<a href=\"").AppendHtml(rt.Url).Append("\">").AppendRich(rt.Text).Append("</a>"); break;
            case RichTextEmailAddress rt: sb.Append("<a href=\"mailto:").AppendHtml(rt.EmailAddress).Append("\">").AppendRich(rt.Text).Append("</a>"); break;
            case RichTextPhoneNumber rt: sb.Append("<a href=\"tel:").AppendHtml(rt.PhoneNumber).Append("\">").AppendRich(rt.Text).Append("</a>"); break;
            case RichTextAnchorLink rt: sb.Append("<a href=\"#").AppendHtml(rt.AnchorName).Append("\">").AppendRich(rt.Text).Append("</a>"); break;
            case RichTextReferenceLink rt: sb.Append("<a href=\"#").AppendHtml(rt.ReferenceName).Append("\">").AppendRich(rt.Text).Append("</a>"); break;
            case RichTextAnchor rt: sb.Append("<a name=\"").AppendHtml(rt.Name).Append("\"></a>"); break;
            case RichTextReference rt: sb.Append("<tg-reference name=\"").AppendHtml(rt.Name).Append("\">").AppendRich(rt.Text).Append("</tg-reference>"); break;
            case RichTextButton rt: sb.AppendRichBtn(rt.Button); break;
        }
        return sb;
    }

    static StringBuilder AppendRich(this StringBuilder sb, RichBlockCaption? caption)
    {
        if (caption == null) return sb;
        sb.Append("\n<figcaption>").AppendRich(caption.Text);
        if (caption.Credit != null) sb.Append("<cite>").AppendRich(caption.Credit).Append("</cite>");
        return sb.Append("</figcaption>");
    }

    static StringBuilder AppendRichBtn(this StringBuilder sb, RichMessageButton btn)
    {
        sb.Append("<tg-button");
        sb.Append(btn switch
        {
            { Url: { } } => $" type=\"url\" url=\"{Escape(btn.Url)}\"",
            { CallbackData: { } } => $" type=\"callback_data\" data=\"{Escape(btn.CallbackData)}\"",
            { WebApp: { } } => $" type=\"web_app\" url=\"{Escape(btn.WebApp)}\"",
            { LoginUrl: { } lu } => $" type=\"login_url\" url=\"{Escape(lu.Url)}\"{(lu.ForwardText == null ? "" : $" forward-text=\"{Escape(lu.ForwardText)}\"")}{(lu.RequestWriteAccess ? " request-write-access" : "")}",
            { SwitchInlineQuery: { } } => $" type=\"switch_inline_query\" query=\"{Escape(btn.SwitchInlineQuery)}\"",
            { SwitchInlineQueryCurrentChat: { } } => $" type=\"switch_inline_query_current_chat\" query=\"{Escape(btn.SwitchInlineQueryCurrentChat)}\"",
            { SwitchInlineQueryChosenChat: { } siqcc } => $" type=\"switch_inline_query_chosen_chat\" query=\"{Escape(siqcc.Query)}\"{string.Concat(new[]
                { (siqcc.AllowUserChats, "allow-user-chats"), (siqcc.AllowBotChats, "allow-bot-chats"), (siqcc.AllowGroupChats, "allow-group-chats"), (siqcc.AllowChannelChats, "allow-channel-chats")
                            }.Where(t => t.Item1).Select(t => t.Item2))}\"",
            { CopyText: { } } => $" type=\"copy_text\" text=\"{Escape(btn.CopyText)}\"",
            { Disabled: { } } => " type=\"disabled\"",
            _ => ""
        });
        if (btn.Style != null) sb.Append(" style=\"").Append(btn.Style.Value.ToString().ToLowerInvariant()).Append('"');
        sb.Append('>');
        sb.AppendRich(btn.Text);
        sb.Append("</tg-button>\n");
        return sb;
    }

    static StringBuilder AppendHtml(this StringBuilder sb, string? html)
        => sb.Append(Escape(html)?.Replace("\n", "<br/>"));
#else //!NET6_0_OR_GREATER
#pragma warning disable MA0028
    private static StringBuilder Append(this StringBuilder sb, ReadOnlySpan<char> value) => sb.Append(value.ToString());
    private static StringBuilder Insert(this StringBuilder sb, int index, ReadOnlySpan<char> value) => sb.Insert(index, value.ToString());
#endif
}
