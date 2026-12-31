using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Subproof;

/// <summary>The rules as a JSON file (docs/rules.md).</summary>
public sealed partial record Rules
{
    /// <summary>
    /// Reads a rules file. What it leaves out keeps its starting value and null turns a check off. A name that isn't a
    /// rule is refused, so that a misspelt one isn't silently left out.
    /// </summary>
    /// <exception cref="FormatException">It isn't a rules file; the message says why.</exception>
    public static Rules Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json.TrimStart('\uFEFF'), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, AllowDuplicateProperties = false });
        }
        catch (JsonException e)
        {
            throw new FormatException(e.LineNumber is long line ? $"It isn't valid JSON, at line {line + 1}." : "It isn't valid JSON, or it names a rule twice.", e);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new FormatException("A rules file is a JSON object: { \"maxLineLength\": 42 }.");

            var rules = new Rules();
            foreach (var property in document.RootElement.EnumerateObject())
                rules = rules.With(property.Name, property.Value);

            // A file that has the one says how the limit is counted, also when it turns it off.
            if (document.RootElement.TryGetProperty("cutFrames", out _) && !document.RootElement.TryGetProperty("cutSeconds", out _))
                rules = rules with { CutSeconds = null };
            if (rules.CutFrames is not null && rules.CutSeconds is not null)
                throw new FormatException("\"cutSeconds\" and \"cutFrames\" are the same limit: only one of them can be set.");
            if (rules.MinSeconds > rules.MaxSeconds)
                throw new FormatException("\"minSeconds\" is more than \"maxSeconds\".");
            return rules;
        }
    }

    /// <summary>The rules as a file's text, every rule written out; the limit at a cut the way it is counted.</summary>
    public string ToJson()
    {
        var buffer = new ArrayBufferWriter<byte>();

        // The relaxed encoder writes å and ' as they are; the text is a file's, never put in a page as HTML.
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            if (Name is not null)
                writer.WriteString("name", Name);
            if (Source is not null)
                writer.WriteString("source", Source);
            Write("maxCharactersPerSecond", MaxCharactersPerSecond);
            Write("maxLineLength", MaxLineLength);
            Write("maxLines", MaxLines);
            Write("minSeconds", MinSeconds);
            Write("maxSeconds", MaxSeconds);
            Write("minGapFrames", MinGapFrames);
            Write("closeGapSeconds", CloseGapSeconds);
            if (CutFrames is not null)
                Write("cutFrames", CutFrames);
            else
                Write("cutSeconds", CutSeconds);
            Write("frameRate", FrameRate);
            writer.WriteEndObject();

            void Write(string name, double? value)
            {
                if (value is double number)
                    writer.WriteNumber(name, number);
                else
                    writer.WriteNull(name);
            }
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan) + "\n";
    }

    private Rules With(string name, JsonElement value) => name switch
    {
        "name" => this with { Name = Words(name, value) },
        "source" => this with { Source = Words(name, value) },
        "maxCharactersPerSecond" => this with { MaxCharactersPerSecond = AboveZero(name, value) },
        "maxLineLength" => this with { MaxLineLength = Whole(name, value, 1) },
        "maxLines" => this with { MaxLines = Whole(name, value, 1) },
        "minSeconds" => this with { MinSeconds = AboveZero(name, value) },
        "maxSeconds" => this with { MaxSeconds = AboveZero(name, value) },
        "minGapFrames" => this with { MinGapFrames = Whole(name, value, 0) },
        "closeGapSeconds" => this with { CloseGapSeconds = AboveZero(name, value) },
        "cutSeconds" => this with { CutSeconds = AboveZero(name, value) },
        "cutFrames" => this with { CutFrames = Whole(name, value, 1) },
        "frameRate" => this with { FrameRate = AboveZero(name, value) ?? throw new FormatException("\"frameRate\" can't be null: gaps are counted in frames.") },
        _ => throw new FormatException($"\"{name}\" isn't a rule. The rules are name, source, maxCharactersPerSecond, maxLineLength, maxLines, minSeconds, maxSeconds, minGapFrames, closeGapSeconds, cutSeconds, cutFrames and frameRate."),
    };

    private static string? Words(string name, JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.String => value.GetString(),
        _ => throw new FormatException($"\"{name}\" must be text in quotes."),
    };

    private static double? AboveZero(string name, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && number > 0 && double.IsFinite(number))
            return number;
        throw new FormatException($"\"{name}\" must be a number above 0, or null to turn it off.");
    }

    private static int? Whole(string name, JsonElement value, int least)
    {
        if (value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number >= least)
            return number;
        throw new FormatException($"\"{name}\" must be a whole number, {least} or more, or null to turn it off.");
    }
}
