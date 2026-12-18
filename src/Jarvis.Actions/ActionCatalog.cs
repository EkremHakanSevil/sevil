using Jarvis.Actions.Apps;
using Jarvis.Actions.Media;
using Jarvis.Actions.Os;
using Jarvis.Actions.Web;

namespace Jarvis.Actions;

public static class ActionCatalog
{
    /// <summary>Jarvis'in bildiği bütün işler.</summary>
    public static IEnumerable<IJarvisAction> Create(Func<Task<AppCatalog>> apps, TimerService timers) =>
    [
        new OpenAppAction(apps), new CloseAppAction(), new UninstallAppAction(apps),
        new PlayMusicAction(apps), ..MediaKeyAction.All(), ..VolumeAction.All(),
        ..SearchAction.All(), new OpenSiteAction(),
        new OpenFolderAction(), new ScreenshotAction(), new LockAction(), ..PowerAction.All(),
        new TimeAction(), new TimerAction(timers),
    ];
}
