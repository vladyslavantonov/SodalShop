namespace SodaL_coursework.Extensions;

public static class ComparisonSession
{
    public const string Key = "Catalog.Comparison";
    public const int Limit = 4;

    public static int[] Read(ISession session) =>
        (session.Get<int[]>(Key) ?? []).Where(id => id > 0).Distinct().Take(Limit).ToArray();

    public static void Write(ISession session, IEnumerable<int> ids)
    {
        var selection = ids.Distinct().Take(Limit).ToArray();
        if (selection.Length == 0)
            session.Remove(Key);
        else
            session.Set(Key, selection);
    }
}
