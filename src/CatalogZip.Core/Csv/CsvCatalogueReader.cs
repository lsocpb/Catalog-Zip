using System.Text;
using CsvHelper;

namespace CatalogZip.Core.Csv;

public static class CsvCatalogueReader
{
    public static Catalogue Read(Stream input, int maximumRecords = 10_000, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        // Disable BOM-based encoding detection: UTF-16/32 must not be silently accepted.
        using var reader = new StreamReader(input, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        return Read(reader, maximumRecords, cancellationToken);
    }

    public static Catalogue Read(TextReader input, int maximumRecords = 10_000, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumRecords);
        cancellationToken.ThrowIfCancellationRequested();
        var configuration = new CsvReaderOptions
        {
            HasHeader = false,
            Separator = ',',
            SkipEmptyLines = false,
            IncludeValuesInExceptions = false,
            MalformedData = CsvMalformedDataHandling.Throw,
        };
        using var parser = CsvReader.Create(input, configuration, leaveOpen: true);
        var recordNumber = 0;
        var attemptedRecord = 0;
        try
        {
            if (!parser.Read())
            {
                throw new CatalogueInputException("INVALID_CSV", "CSV header is missing.");
            }

            var header = ReadFields(parser);
            RejectNullCharacters(header);
            var headers = new CsvHeaders(header);
            var rows = new List<CsvProductRow>();
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                attemptedRecord = recordNumber + 1;
                if (!parser.Read())
                {
                    break;
                }

                recordNumber++;
                if (recordNumber > maximumRecords)
                {
                    throw new CatalogueInputException("LIMIT_EXCEEDED", $"CSV exceeds the limit of {maximumRecords} parsed data records.", recordNumber);
                }

                var record = ReadFields(parser);
                RejectNullCharacters(record);
                if (record.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                if (record.Length != header.Length)
                {
                    throw new CatalogueInputException("INVALID_CSV", $"Data record {recordNumber} has {record.Length} fields; expected {header.Length}.", recordNumber);
                }

                rows.Add(new CsvProductRow(recordNumber, headers.Read(record, "handle"), headers.Read(record, "title"),
                    headers.Read(record, "sku"), headers.Read(record, "image"), headers.Read(record, "position"), headers.Read(record, "variant")));
            }

            return CatalogueBuilder.Build(recordNumber, rows);
        }
        catch (DecoderFallbackException)
        {
            throw new CatalogueInputException("UNSUPPORTED_ENCODING", "CSV must use valid UTF-8 encoding.");
        }
        catch (CsvFormatException)
        {
            // CsvHelper exceptions can contain raw CSV. Expose only a safe logical record index.
            var location = attemptedRecord == 0 ? "header" : $"data record {attemptedRecord} (header excluded)";
            throw new CatalogueInputException("INVALID_CSV", $"Malformed CSV in {location}.", attemptedRecord == 0 ? null : attemptedRecord);
        }
    }

    private static string[] ReadFields(CsvReader parser) => Enumerable.Range(0, parser.FieldCount).Select(parser.GetString).ToArray();

    private static void RejectNullCharacters(string[] record)
    {
        if (record.Any(field => field.Contains('\0', StringComparison.Ordinal)))
        {
            throw new CatalogueInputException("UNSUPPORTED_ENCODING", "CSV must use UTF-8 without NUL characters; UTF-16/32 is unsupported.");
        }
    }
}

internal sealed record CsvProductRow(int SourceRecord, string? Handle, string? Title, string? Sku, string? ImageUrl, string? Position, string? VariantImageUrl);
