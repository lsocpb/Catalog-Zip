namespace CatalogZip.Cli;

internal sealed record CliArguments(string Command, string Input, string? Output, IReadOnlyList<string> ProductIds)
{
    public const string Usage = "Usage: inspect --input <csv> [--product-id <id> ...] | plan --input <csv> --output <json> [--product-id <id> ...]";

    public static CliArguments Parse(string[] args)
    {
        if (args.Length == 0 || args[0] is not ("inspect" or "plan"))
        {
            throw new ArgumentException("Expected inspect or plan command.");
        }

        string? input = null;
        string? output = null;
        var productIds = new List<string>();
        for (var index = 1; index < args.Length; index += 2)
        {
            if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]) || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException("Every option requires a value.");
            }

            switch (args[index])
            {
                case "--input" when input is null:
                    input = args[index + 1];
                    break;
                case "--output" when output is null && args[0] == "plan":
                    output = args[index + 1];
                    break;
                case "--product-id":
                    productIds.Add(args[index + 1]);
                    break;
                default:
                    throw new ArgumentException("Unknown, repeated or inapplicable option.");
            }
        }

        if (input is null || (args[0] == "plan" && output is null))
        {
            throw new ArgumentException("Required input or output option is missing.");
        }

        return new CliArguments(args[0], input, output, productIds);
    }
}
