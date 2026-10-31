namespace CatalogZip.Cli;

internal sealed record CliArguments(string Command, string Input, string? Output, IReadOnlyList<string> ProductIds, bool Overwrite)
{
    public const string Usage = "Usage: inspect --input <csv> [--product-id <id> ...] | plan --input <csv> --output <json> [--product-id <id> ...] | export --input <csv> --output <zip> [--product-id <id> ...] [--overwrite]";

    public static CliArguments Parse(string[] args)
    {
        if (args.Length == 0 || args[0] is not ("inspect" or "plan" or "export"))
        {
            throw new ArgumentException("Expected inspect, plan or export command.");
        }

        string? input = null;
        string? output = null;
        var productIds = new List<string>();
        var overwrite = false;
        for (var index = 1; index < args.Length;)
        {
            if (args[index] == "--overwrite" && args[0] == "export" && !overwrite)
            {
                overwrite = true;
                index++;
                continue;
            }

            if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]) || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException("Every option requires a value.");
            }

            switch (args[index])
            {
                case "--input" when input is null:
                    input = args[index + 1];
                    break;
                case "--output" when output is null && args[0] is "plan" or "export":
                    output = args[index + 1];
                    break;
                case "--product-id":
                    productIds.Add(args[index + 1]);
                    break;
                default:
                    throw new ArgumentException("Unknown, repeated or inapplicable option.");
            }

            index += 2;
        }

        if (input is null || (args[0] is "plan" or "export" && output is null))
        {
            throw new ArgumentException("Required input or output option is missing.");
        }

        return new CliArguments(args[0], input, output, productIds, overwrite);
    }
}
