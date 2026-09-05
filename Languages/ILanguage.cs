namespace KerkenezNews.Languages
{
    public interface ILanguage
    {
        string Code { get; }
        string Name { get; }
        string GetString(string key);
        bool HasString(string key);
    }
}
