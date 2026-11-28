using Launchr.Core;

namespace Launchr.ViewModels;

// Recréé à chaque changement de langue : les libellés sont calculés à la lecture.
public sealed class SourceStatusItem(SourceStatus status, string logPath)
{
    public string Source => status.Source;
    public bool IsError => status.State == SourceState.Error;
    public bool IsMissing => status.State == SourceState.NotInstalled;
    public string Name => Loc.Get("SourceName." + status.Source);
    public string Label => Loc.Format("SourceStatus.Label", Name, status.State switch
    {
        SourceState.Found => Loc.Count(status.Count),
        SourceState.NotInstalled => Loc.Get("SourceState.NotInstalled"),
        _ => Loc.Format("SourceState.Error", Loc.Count(status.Count))
    });
    public string Tooltip => status.State switch
    {
        SourceState.Found => Loc.Get("SourceState.FoundHint"),
        SourceState.NotInstalled => Loc.Get("SourceState.NotInstalledHint"),
        _ => Loc.Format("SourceState.ErrorHint", logPath)
    };
    public string RefreshLabel => Loc.Format("Action.RefreshSourceNamed", Name);
}
