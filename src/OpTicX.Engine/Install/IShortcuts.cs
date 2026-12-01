namespace OpTicX.Engine.Install
{
    public interface IShortcuts
    {
        void Create(string lnkPath, string targetExe, string description);
        // Does nothing when the shortcut does not exist.
        void Delete(string lnkPath);
    }
}
