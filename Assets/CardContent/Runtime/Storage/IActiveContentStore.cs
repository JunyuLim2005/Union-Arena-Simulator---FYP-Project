namespace FYP.CardContent
{
    public interface IActiveContentStore
    {
        ActiveContentVersion Load();

        void Save(ActiveContentVersion version);

        void Clear();
    }
}
