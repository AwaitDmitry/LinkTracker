namespace LinkTracker.Scrapper.Configuration;

public class DatabaseOptions
{
    public const string SectionName = "Database";

    public string ConnectionString { get; set; } = string.Empty;

    public AccessType AccessType { get; set; } = AccessType.Sql;
}
