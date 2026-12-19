using Sevil.Actions.Apps;
using Sevil.Actions.Llm;
using Sevil.Actions.Media;
using Sevil.Actions.Os;
using Sevil.Actions.Weather;
using Sevil.Actions.Web;

namespace Sevil.Actions;

public static class ActionCatalog
{
    /// <summary>S.E.V.I.L'in bildiği bütün işler.</summary>
    public static IEnumerable<ISevilAction> Create(Func<Task<AppCatalog>> apps, ReminderService reminders, Func<string> manualLocation, LocalLlm llm) =>
    [
        new OpenAppAction(apps), new CloseAppAction(), new UninstallAppAction(apps),
        new PlayMusicAction(apps, new SongResolver(llm)), ..MediaKeyAction.All(), ..VolumeAction.All(),
        ..SearchAction.All(), new OpenSiteAction(),
        new OpenFolderAction(), new ScreenshotAction(), new LockAction(), ..PowerAction.All(),
        new TimeAction(), new TimerAction(reminders), new ReminderAction(reminders), new ReminderListAction(reminders), new ReminderCancelAction(reminders), new WeatherAction(new LocationService(manualLocation)),
        new NewsAction(), new AnswerAction(llm), new ScreenExplainAction(llm),
        new BluetoothAction(connect: true), new BluetoothAction(connect: false),
        new WifiAction(on: true), new WifiAction(on: false), new BrightnessAction(), new AudioOutputAction(),
        new ThemeAction(dark: true), new ThemeAction(dark: false), new SettingsOpenAction(),
    ];
}
