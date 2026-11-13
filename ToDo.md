## :bust_in_silhouette:  (13.11.2026 15:58)
Erläutern des ausgewählten Codes in [#file:'C:\Users\Tillmann\source\repos\BalkenBlick\BalkenBlick\ViewModels\MainViewModel.cs':97-101:98](#file_C:\Users\Tillmann\source\repos\BalkenBlick\BalkenBlick\ViewModels\MainViewModel.cs_97-101_98)
## :speech_balloon: GitHub Copilot
1. MainViewModel.cs Zeilen 90–108 lesen :white_check_mark:
Der ausgewählte Code implementiert eine **partielle Änderungsmethode** für die Eigenschaft `CurrentEvent`:
```csharp
// Event Logik
partial void OnEventCurrentEventChanged()
{
}
```

- Der Kommentar `// Event Logik` kennzeichnet den Beginn der Logik für Ereignisse.
- `OnEventCurrentEventChanged` folgt dem Namensschema des **CommunityToolkit.Mvvm**.
- Wenn `CurrentEvent` geändert wird, sucht das MVVM-Toolkit automatisch nach dieser Methode und ruft sie auf.
- Die Methode ist `partial`, weil ihre Deklaration vermutlich durch eine mit `[ObservableProperty]` gekennzeichnete Eigenschaft generiert wird.
- Derzeit ist der Methodenrumpf leer. Es passiert beim Ändern von `CurrentEvent` also noch nichts.
- Die Methode kann später beispielsweise verwendet werden, um abhängige Eigenschaften zu aktualisieren, eine Auswahl zu speichern oder weitere Aktionen auszulösen.

Beispiel:
```csharp
partial void OnEventCurrentEventChanged(EventItem? value)
{
    // Reaktion auf die Änderung von CurrentEvent
}
```

Die genaue Parameterform hängt davon ab, wie `CurrentEvent` im ViewModel definiert ist.

___

## :bust_in_silhouette:
Warum wird oben genannte Funktion OnEventCurrentEventChanged() keine Defininierende Deklaration gefunden? Sie ist doch in IEventService deklarierrt?
## :speech_balloon: GitHub Copilot

1. IEventService.cs Zeilen 1–100 lesen :white_check_mark:
1. MainViewModel.cs Zeilen 1–115 lesen :white_check_mark:
1. 1 Ergebnisse für Symbol CurrentEventChanged gefunden :white_check_mark:

1. EventService.cs Zeilen 1–100 lesen :white_check_mark:
1. 1 Ergebnisse für Symbol CurrentEvent gefunden :white_check_mark:
1. 8 Ergebnisse für Symbol CurrentEvent gefunden :white_check_mark:
`OnEventCurrentEventChanged()` wird nicht gefunden, weil es sich um **zwei unterschiedliche Konzepte** handelt:

1. `IEventService` deklariert ein **Event**:
```csharp
event EventHandler? CurrentEventChanged;
```

2. `OnEventCurrentEventChanged()` wäre dagegen eine automatisch erkannte **CommunityToolkit-Mvvm-Partial-Methode** für eine mit `[ObservableProperty]` deklarierte Eigenschaft `CurrentEvent`.

In `MainViewModel` gibt es jedoch keine solche Eigenschaft. Dort existiert lediglich das Service-Feld:
```csharp
private readonly IEventService _eventService;
```

Außerdem gehört `CurrentEvent` zum `IEventService`, nicht zum `MainViewModel`:
```csharp
EventSettingsModel? CurrentEvent { get; set; }
```

Deshalb kann das MVVM-Toolkit für `MainViewModel` keine definierende Deklaration für `OnEventCurrentEventChanged()` generieren. Die Methode ist aktuell eine `partial`-Methode ohne zugehörige generierte Methode oder Eigenschaft.

## Korrekte Lösung: Event abonnieren

Im Konstruktor von `MainViewModel` kann das Service-Event abonniert werden:
```csharp
public MainViewModel(
    EventSettingsViewModel eventSettingsVm,
    IAppSettingsService appSettingsService,
    ICameraDisplayService cameraDisplayService,
    IMkvPlaybackService mkvPlaybackService,
    IEventService eventService,
    Func<CameraDeviceInfo, ICameraPipelineService> pipelineFactory)
{
    _appSettingsService = appSettingsService;
    _playbackService = mkvPlaybackService;
    _eventService = eventService;
    CameraDisplayService = cameraDisplayService;
    _eventSettingsVm = eventSettingsVm;
    _pipelineFactory = pipelineFactory;

    _eventService.CurrentEventChanged += OnCurrentEventChanged;

    _appSettingsService.LoadSettingsAsync();
}

private void OnCurrentEventChanged(object? sender, EventArgs e)
{
    // Reaktion auf die Änderung von _eventService.CurrentEvent
}
```

Das Event wird in `EventService` ausgelöst:
```csharp
CurrentEventChanged?.Invoke(this, EventArgs.Empty);
```

Damit wird `OnCurrentEventChanged` aufgerufen, sobald `CurrentEvent` im `EventService` geändert wurde.

Die bisherige Methode sollte entfernt werden:
```csharp
partial void OnEventCurrentEventChanged()
{
}
```

Falls stattdessen eine Toolkit-Eigenschaft im `MainViewModel` gewünscht ist, müsste dort eine eigene `[ObservableProperty]`-Eigenschaft `CurrentEvent` angelegt werden. Das wäre dann aber eine separate Eigenschaft und nicht automatisch mit `_eventService.CurrentEvent` synchronisiert.

___

## :bust_in_silhouette:
[#error:CS0123:'Keine Überladung für "OnEventCurrentEventChanged" stimmt mit dem Delegaten "EventHandler" überein.':'C:\Users\Tillmann\source\repos\BalkenBlick\BalkenBlick\ViewModels\MainViewModel.cs':72](#error_CS0123_Keine-Überladung-für-"OnEventCurrentEventChanged"-stimmt-mit-dem-Delegaten-"EventHandler"-überein._C:\Users\Tillmann\source\repos\BalkenBlick\BalkenBlick\ViewModels\MainViewModel.cs_72) Warum geht das nicht?
## :speech_balloon: GitHub Copilot
1. MainViewModel.cs Zeilen 55–110 lesen :white_check_mark:
Der Fehler entsteht, weil `CurrentEventChanged` ein `EventHandler` ist:
```csharp
event EventHandler? CurrentEventChanged;
```

Ein `EventHandler` erwartet eine Methode mit genau dieser Signatur:
```csharp
void Methode(object? sender, EventArgs e)
```

Deine aktuelle Methode hat jedoch keine Parameter:
```csharp
partial void OnEventCurrentEventChanged()
{
}
```

Deshalb passt sie nicht zum Delegaten `EventHandler`.

Verwende stattdessen:
```csharp
private void OnEventCurrentEventChanged(object? sender, EventArgs e)
{
    var currentEvent = _eventService.CurrentEvent;

    // Reaktion auf die Änderung von CurrentEvent
}
```

Die Registrierung im Konstruktor kann dann unverändert bleiben:
```csharp
_eventService.CurrentEventChanged += OnEventCurrentEventChanged;
```

`partial` muss hier entfernt werden. `partial` ist für die vom CommunityToolkit.Mvvm generierten Änderungsmethoden gedacht, zum Beispiel:
```csharp
partial void OnActiveCameraDetailsChanged(CameraDeviceInfo? value)
{
}
```

Diese Methode gehört zur generierten Observable-Eigenschaft `ActiveCameraDetails`. `OnEventCurrentEventChanged` gehört hingegen zu einem Service-Event und benötigt deshalb die `EventHandler`-Signatur.

___

## :bust_in_silhouette:
Aktuell besitzt dieses ViewModel mein CurrentEvent. Wo gehört das eigentlich hin? Ist das in sauberem MVVM Pattern an der richtigen Stelle? Oder sollte das wo anders hin? Es soll immer nur genau ein Objekt geben der Klasse EventSettingsModel. Vermutlich sollte das vermutlich viel eher eine EventSettingsEntity sein und ich im ViewModel ein entsprechenden UIModel dafür erstellen?
## :speech_balloon: GitHub Copilot

1. EventSettingsViewModel.cs Zeilen 1–180 lesen :white_check_mark:
1. EventSettingsModel.cs Zeilen 1–180 lesen :white_check_mark:
1. 8 Ergebnisse für Symbol CurrentEvent gefunden :white_check_mark:
1. MainViewModel.cs Zeilen 1–80 lesen :white_check_mark:
1. 14 Ergebnisse für Symbol IEventService gefunden :white_check_mark:
1. App.axaml.cs Zeilen 20–55 lesen :white_check_mark:
1. EventDbContext.cs Zeilen 1–55 lesen :white_check_mark:
## Kurzantwort

Die **Quelle des aktuellen Events gehört in einen zentralen Service**, nicht in ein ViewModel. Deine aktuelle Richtung ist daher grundsätzlich richtig:
```plaintext
EventService
    └── CurrentEvent

EventSettingsViewModel
    └── stellt CurrentEvent für die UI bereit
```

Da `IEventService` in `App.axaml.cs` als Singleton registriert ist, gibt es serviceweit genau eine Instanz des aktuellen Events:
```csharp
collection.AddSingleton<IEventService, EventService>();
```

Das ist für deinen Anwendungsfall korrekt.

## Was momentan problematisch ist

### 1. Das Interface erlaubt unkontrollierte Änderungen

Aktuell ist die Eigenschaft so definiert:
```csharp
EventSettingsModel? CurrentEvent { get; set; }
```

Damit kann jeder Verbraucher den Wert direkt ändern, ohne dass `CurrentEventChanged` ausgelöst wird. Dadurch kann die Anwendung inkonsistent werden.

Besser:
```csharp
EventSettingsModel? CurrentEvent { get; }
```

Nur der `EventService` darf das aktuelle Event setzen. Änderungen erfolgen ausschließlich über Methoden wie:

- `CreateNewEventAsync`
- `LoadEventAsync`
- `CloseEventAsync`

Im Service:
```csharp
private EventSettingsModel? _currentEvent;

public EventSettingsModel? CurrentEvent => _currentEvent;
```

Beim Erzeugen oder Laden wird dann `_currentEvent` gesetzt und anschließend das Event ausgelöst.

## 2. Das `EventSettingsViewModel` sollte auf Änderungen reagieren

Aktuell liest das ViewModel den Wert zwar korrekt aus dem Service:
```csharp
public EventSettingsModel? EventSettingsModel => _eventService.CurrentEvent;
```

Es informiert die UI aber nur manuell in `NewEventAsync`:
```csharp
OnPropertyChanged(nameof(EventSettingsModel));
OnPropertyChanged(nameof(HasEventContext));
```

Das funktioniert nur für diesen einen Codepfad. Wenn später ein Event geladen oder geschlossen wird, muss dieselbe Aktualisierung ebenfalls erfolgen.

Besser ist, dass `EventSettingsViewModel` das zentrale Event abonniert:
```csharp
public EventSettingsViewModel(
    IEventService eventService,
    IAppSettingsService appSettingsService,
    IDialogService dialogService)
{
    _eventService = eventService;
    _appSettingsService = appSettingsService;
    _dialogService = dialogService;

    _eventService.CurrentEventChanged += OnCurrentEventChanged;
}

private void OnCurrentEventChanged(object? sender, EventArgs e)
{
    CurrentEventNameDisplay =
        _eventService.CurrentEvent?.EventName
        ?? "Kein Event ausgewählt";

    OnPropertyChanged(nameof(EventSettingsModel));
    OnPropertyChanged(nameof(HasEventContext));
}
```

Dafür benötigt die Datei:
```csharp
using System;
```

Dann kann die manuelle Aktualisierung aus `NewEventAsync` entfernt werden:
```csharp
await _eventService.CreateNewEventAsync(selectedEventName);
```

Das Event sorgt anschließend automatisch für die UI-Aktualisierung.

## Gehört `EventSettingsModel` in ein ViewModel?

Nein. Das Modell sollte nicht in das ViewModel verschoben werden, nur weil es von der UI angezeigt wird.

Eine sinnvolle Aufteilung wäre:
```plaintext
Models/
    EventSettingsModel.cs       // Anwendungsmodell oder DTO

Persistence/
    EventEntity.cs              // Datenbankmodell

Services/
    EventService.cs             // besitzt das aktuelle Event

ViewModels/
    EventSettingsViewModel.cs   // UI-Zustand und UI-Befehle
```

Das `EventSettingsViewModel` darf also durchaus eine Referenz auf `EventSettingsModel` anbieten:
```csharp
public EventSettingsModel? EventSettingsModel => _eventService.CurrentEvent;
```

Wichtig ist nur, dass das ViewModel nicht selbst die zentrale Quelle des Events wird.

## `EventSettingsEntity` oder `EventSettingsModel`?

In deinem Projekt existiert bereits ein `EventEntity`:
```csharp
public DbSet<EventEntity> EventSettings => Set<EventEntity>();
```

Daher würde ich die Begriffe so verwenden:

- `EventEntity`: Datenbankmodell für Entity Framework
- `EventSettingsModel`: Modell für den aktuellen Anwendungskontext
- `EventSettingsViewModel`: Darstellung und Bedienung in der UI

Falls `EventSettingsModel` exakt der Datenbankstruktur entspricht und direkt von Entity Framework verwendet wird, könnte man es in `EventEntity` umbenennen. Wenn es aber bewusst als Anwendungsmodell zwischen Datenbank und UI dient, ist die aktuelle Trennung besser.

## Empfehlung für deine konkrete Struktur

1. `IEventService.CurrentEvent` auf `get` beschränken.
2. `EventService` als Singleton beibehalten.
3. Das aktuelle Event ausschließlich im `EventService` verwalten.
4. `EventSettingsViewModel` auf `CurrentEventChanged` abonnieren lassen.
5. Die Event-Abonnement-Logik aus `MainViewModel` entfernen, sofern `MainViewModel` nicht selbst auf Eventänderungen reagieren muss.
6. `EventEntity` nur für die Datenbank verwenden.
7. Nicht zwingend ein zusätzliches UI-Modell erstellen, solange die UI nur `EventName` und `EventPath` anzeigt.

Damit bleibt die Verantwortlichkeit klar:
```plaintext
EventService              = zentraler Zustand und Lebenszyklus
EventSettingsViewModel    = UI-Projektion und Benutzeraktionen
EventSettingsModel        = Anwendungsdaten
EventEntity               = Persistenzdaten
```

___

## :bust_in_silhouette:
Wer erstellt und besitzt  EventSettingsModel? Sind die Models meine Anwendungslogik, oder nur das, was ich in der UI anzeige? Bei Athletes und Attemps ist es glaube ich anders.
## :speech_balloon: GitHub Copilot

1. EventSettingsModel.cs Zeilen 1–80 lesen :white_check_mark:
1. EventService.cs Zeilen 1–75 lesen :white_check_mark:
1. get_file konnte nicht ausgeführt werden :negative_squared_cross_mark:
1. get_file konnte nicht ausgeführt werden :negative_squared_cross_mark:
1. get_file konnte nicht ausgeführt werden :negative_squared_cross_mark:

1. EventEntity.cs Zeilen 1–100 lesen :white_check_mark:
1. AthleteEntity.cs Zeilen 1–100 lesen :white_check_mark:
1. AttemptEntity.cs Zeilen 1–100 lesen :white_check_mark:
1. 5 Ergebnisse für Symbol EventSettingsModel gefunden :white_check_mark:
1. AthleteManagementViewModel.cs Zeilen 1–140 lesen :white_check_mark:
## `EventSettingsModel`: Wer erstellt und besitzt es?

In deinem aktuellen Code erstellt der `EventService` das Objekt:
```csharp
_currentEvent = new EventSettingsModel
{
    EventName = eventName,
    EventPath = eventPath
};
```

Der `EventService` besitzt anschließend die einzige Referenz darauf:
```csharp
private EventSettingsModel? _currentEvent;

public EventSettingsModel? CurrentEvent => _currentEvent;
```

Das `EventSettingsViewModel` besitzt das Objekt nicht. Es stellt lediglich eine Projektion für die UI bereit:
```csharp
public EventSettingsModel? EventSettingsModel => _eventService.CurrentEvent;
```

Die Struktur ist somit:
```plaintext
EventService
    └── besitzt CurrentEvent

EventSettingsViewModel
    └── liest CurrentEvent aus dem Service

UI
    └── bindet an EventSettingsViewModel
```

Da `IEventService` als Singleton registriert ist, gibt es innerhalb deiner Anwendung genau einen zentralen `EventService` und damit genau einen aktuellen Event-Kontext:
```csharp
collection.AddSingleton<IEventService, EventService>();
```

Das ist grundsätzlich korrekt.

## Sind `Models` deine Anwendungslogik?

Nein. Ein Model enthält normalerweise **Daten**, aber nicht zwingend Anwendungslogik.

Der Begriff `Model` wird allerdings oft für verschiedene Dinge verwendet:

| Typ | Aufgabe |
|---|---|
| `EventEntity` | Datenbankmodell für Entity Framework |
| `EventSettingsModel` | Datenmodell für den aktuellen Anwendungskontext |
| `AthleteModel` | UI-/Präsentationsmodell für die Anzeige |
| `EventSettingsViewModel` | UI-Zustand, Commands und UI-Logik |
| `EventService` | Anwendungslogik und Verwaltung des aktuellen Events |

Die eigentliche Anwendungslogik sollte hauptsächlich in Services beziehungsweise in der Domain liegen, nicht in einfachen Datenklassen.

## Der Unterschied zu Athleten und Versuchen

Bei Athleten hast du die Trennung bereits deutlicher umgesetzt.

### Datenbankmodelle
```csharp
public class AthleteEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? Bib { get; set; }
    public int SequenceNumber { get; set; }

    public ICollection<AttemptEntity> Attempts { get; set; } = new List<AttemptEntity>();
}
```
```csharp
public class AttemptEntity
{
    public int Id { get; set; }
    public int AthleteEntityId { get; set; }
    public int AttemptNumber { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public int MkvFrameNumber { get; set; }
}
```

Diese Klassen repräsentieren Datenbankzeilen und sind deshalb `Entities`.

### UI-Modelle

Im `AthleteManagementViewModel` werden daraus UI-Modelle erzeugt:
```csharp
var athleteVm = new AthleteModel
{
    Id = entity.Id,
    AthleteName = entity.Name,
    Bib = entity.Bib,
    SequenceNumber = entity.SequenceNumber
};
```

Das ist eine gute Trennung:
```plaintext
AthleteEntity
    └── Datenbank

AthleteModel
    └── UI-Daten

AthleteManagementViewModel
    └── UI-Logik und Commands
```

## Wie sollte es beim Event aussehen?

Du könntest dieselbe Trennung verwenden:
```plaintext
EventEntity
    └── Datenbankmodell

EventSettingsModel
    └── Anwendungsmodell bzw. aktueller Event-Kontext

EventSettingsViewModel
    └── UI-Modell und UI-Logik
```

Aktuell gibt es bereits `EventEntity`:
```csharp
public class EventEntity
{
    public string? EventName { get; set; }
    public string? EventPath { get; set; }
}
```

Damit ist `EventSettingsModel` **nicht automatisch eine Entity**. Es ist im Moment eher ein Anwendungs- oder Session-Modell, das beschreibt:

- welches Event aktuell geöffnet ist,
- wie es heißt,
- wo seine Daten liegen.

Das ist etwas anderes als die Datenbankrepräsentation eines Events.

## Sollte `EventSettingsModel` in ein UI-Modell umgewandelt werden?

Nicht zwingend. Für die aktuellen Eigenschaften ist das direkte Weiterreichen noch vertretbar:
```csharp
public EventSettingsModel? EventSettingsModel => _eventService.CurrentEvent;
```

Wenn das Modell aber später komplexer wird oder die UI andere Eigenschaften benötigt als die Anwendung, wäre ein eigenes UI-Modell sinnvoll:
```csharp
public partial class EventSettingsUiModel : ObservableObject
{
    [ObservableProperty]
    private string _eventName = string.Empty;

    [ObservableProperty]
    private string? _eventPath;
}
```

Dann würde das ViewModel das Anwendungsmodell in das UI-Modell übertragen. Für zwei einfache Eigenschaften wäre das momentan allerdings zusätzlicher Aufwand ohne großen Nutzen.

## Wichtig: `CurrentEvent` sollte nur über den Service geändert werden

Diese Definition ist sinnvoll:
```csharp
EventSettingsModel? CurrentEvent { get; }
```

Damit kann nur der `EventService` den aktuellen Event wechseln. Das verhindert, dass ein ViewModel den Wert direkt ändert und dabei vergessen wird, `CurrentEventChanged` auszulösen.

Die Verantwortlichkeiten wären dann:
```plaintext
EventService
    - erstellt EventSettingsModel
    - lädt ein Event
    - schließt ein Event
    - besitzt CurrentEvent
    - löst CurrentEventChanged aus

EventSettingsViewModel
    - zeigt CurrentEvent an
    - reagiert auf CurrentEventChanged
    - stellt UI-Commands bereit

EventSettingsModel
    - enthält die Daten des aktuellen Anwendungsevents

EventEntity
    - enthält die persistierten Eventdaten
```

Die bestehende Struktur ist also nicht grundsätzlich falsch. Der wesentliche Unterschied zu Athleten ist nur, dass du beim Event momentan noch kein separates UI-Modell benötigst, während `AthleteModel` und `AttemptModel` bereits gezielt für die UI verwendet werden.

___

## :bust_in_silhouette:
Kann ich EventService eine EventEntity statt eines EventSettignsModel besitzen lassen? Mir gefällt nicht, dass bei Athleten und Attemps AthleteModel und AttempModel nur für die UI darstellung sind, EventSettingsModel aber die Anwendungsdaten hat, die bearbeitet werden.
## :speech_balloon: GitHub Copilot
Ja. Das ist sogar konsistenter mit deiner bestehenden Struktur: `EventService` kann `EventEntity` besitzen, während `EventSettingsViewModel` ausschließlich die UI repräsentiert.

## Empfohlene Struktur
```plaintext
EventService
    └── besitzt EventEntity? CurrentEvent

EventEntity
    └── Anwendungs- und Persistenzdaten des Events

EventSettingsViewModel
    └── UI-Daten, Commands und Benachrichtigungen
```

Damit wären `EventEntity`, `AthleteEntity` und `AttemptEntity` alle die zentralen Datenobjekte. `EventSettingsModel` könntest du anschließend entfernen.

## `IEventService`
```csharp
using BalkenBlick.Persistence;

public interface IEventService
{
    EventEntity? CurrentEvent { get; }

    bool HasEventContext { get; }

    event EventHandler? CurrentEventChanged;
    event EventHandler? EventCreatedOrLoaded;
    event EventHandler? EventCreated;
    event EventHandler? EventLoaded;
    event EventHandler? EventClosed;

    Task CreateNewEventAsync(string eventName);
    Task LoadEventAsync(string eventPath);
    Task CloseEventAsync();
}
```

## `EventService`
```csharp
using BalkenBlick.Persistence;

public class EventService : IEventService
{
    private readonly IAppSettingsService _appSettingsService;

    private EventEntity? _currentEvent;

    public EventEntity? CurrentEvent => _currentEvent;

    public bool HasEventContext =>
        _currentEvent is not null &&
        !string.IsNullOrWhiteSpace(_currentEvent.EventName);

    public event EventHandler? CurrentEventChanged;
    public event EventHandler? EventCreatedOrLoaded;
    public event EventHandler? EventCreated;
    public event EventHandler? EventLoaded;
    public event EventHandler? EventClosed;

    public EventService(IAppSettingsService appSettingsService)
    {
        _appSettingsService = appSettingsService;
    }

    public async Task CreateNewEventAsync(string eventName)
    {
        if (string.IsNullOrWhiteSpace(eventName))
        {
            return;
        }

        var eventPath = string.IsNullOrWhiteSpace(
            _appSettingsService.CurrentSettings.BaseDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.MyDocuments),
                "BalkenBlick",
                eventName)
            : Path.Combine(
                _appSettingsService.CurrentSettings.BaseDirectory,
                eventName);

        _currentEvent = new EventEntity
        {
            EventName = eventName,
            EventPath = eventPath
        };

        Directory.CreateDirectory(eventPath);
        Directory.CreateDirectory(
            Path.Combine(eventPath, "Attempt-Export"));

        CurrentEventChanged?.Invoke(this, EventArgs.Empty);
        EventCreatedOrLoaded?.Invoke(this, EventArgs.Empty);
        EventCreated?.Invoke(this, EventArgs.Empty);

        await Task.CompletedTask;
    }
}
```

Da `IEventService` als Singleton registriert ist, besitzt der Service weiterhin genau ein aktuelles Event:
```csharp
collection.AddSingleton<IEventService, EventService>();
```

## UI-Modell

Das ViewModel sollte nicht direkt das `EventEntity` als UI-Zustand verwenden. Es kann die Werte aus dem Service übernehmen:
```csharp
using BalkenBlick.Persistence;
using CommunityToolkit.Mvvm.ComponentModel;

public partial class EventSettingsViewModel : ObservableObject
{
    private readonly IEventService _eventService;

    [ObservableProperty]
    private string _eventName = "Kein Event ausgewählt";

    [ObservableProperty]
    private string? _eventPath;

    public bool HasEventContext => _eventService.HasEventContext;

    public EventSettingsViewModel(
        IEventService eventService,
        IAppSettingsService appSettingsService,
        IDialogService dialogService)
    {
        _eventService = eventService;

        _eventService.CurrentEventChanged += OnCurrentEventChanged;

        UpdateFromCurrentEvent();
    }

    private void OnCurrentEventChanged(object? sender, EventArgs e)
    {
        UpdateFromCurrentEvent();

        OnPropertyChanged(nameof(HasEventContext));
    }

    private void UpdateFromCurrentEvent()
    {
        EventEntity? currentEvent = _eventService.CurrentEvent;

        EventName = currentEvent?.EventName
            ?? "Kein Event ausgewählt";

        EventPath = currentEvent?.EventPath;
    }
}
```

Damit ist `EventSettingsViewModel` für die UI zuständig, während `EventEntity` die eigentlichen Eventdaten enthält.

## Bearbeiten der Daten

Für Änderungen sollte die UI nicht einfach beliebig das Entity verändern. Besser ist ein Service-Befehl:
```csharp
Task RenameCurrentEventAsync(string eventName);
```

Der Service ändert dann das Entity, speichert es und löst anschließend `CurrentEventChanged` aus. Dadurch bleiben Änderungen zentral kontrolliert.

## Ist die Kopplung an `Persistence` problematisch?

`EventService` würde mit dieser Lösung direkt von `BalkenBlick.Persistence.EventEntity` abhängen. Für dein aktuelles Projekt ist das vertretbar und deutlich übersichtlicher.

Bei einer größeren Anwendung würde man meistens drei Typen unterscheiden:
```plaintext
EventEntity       = Datenbankmodell
Event             = Domainmodell
EventSettingsViewModel = UI-Modell
```

Für dein Projekt ist diese zusätzliche Trennung momentan vermutlich nicht notwendig. Die pragmatische Variante wäre:
```plaintext
EventEntity
    = persistierbare Eventdaten und aktueller Anwendungskontext

AthleteEntity
    = persistierbare Athletendaten

AttemptEntity
    = persistierbare Versuchsdaten

EventSettingsViewModel
    = reine UI-Darstellung und UI-Commands
```

Damit wären alle drei Bereiche konsistent aufgebaut. `EventSettingsModel` kannst du dann entfernen, sofern es keine andere Verwendung mehr gibt.

___

## :bust_in_silhouette:
Halt. Irgenwas ist dann immer noch unsauber. Das Interface von AppSettingsService besitz ein Objekt CurrentSettings des Typ AppSettingsModel. Auch nicht von einer Entity. Sollten Entity Classen die Live Programminformationen halten? Im Grunde genommen sollte alles, was es in meinem Programm gibt gleich persistent sein. UI Changes sollen direkt nach änderung über den Service auf die Festplatte. 
## :speech_balloon: GitHub Copilot

1. IAppSettingsService.cs Zeilen 1–100 lesen :white_check_mark:
1. AppSettingsService.cs Zeilen 1–180 lesen :white_check_mark:
1. 1 Ergebnisse für Symbol CurrentSettings gefunden :white_check_mark:
1. AppSettingsModel.cs Zeilen 1–120 lesen :white_check_mark:
Ja, hier ist eine wichtige Unterscheidung nötig:

> **Persistenz und Laufzeitbesitz sind nicht dasselbe.**

Ein Objekt kann im Speicher existieren und gleichzeitig persistiert werden. Es muss deshalb aber nicht zwangsläufig eine `Entity` sein.

## Deine aktuelle Situation

`AppSettingsService` besitzt aktuell ein Objekt im Speicher:
```csharp
public AppSettingsModel CurrentSettings { get; private set; } = new();
```

Dieses Objekt wird aus einer JSON-Datei geladen und wieder dorthin gespeichert. `AppSettingsModel` ist damit ein **persistiertes Konfigurationsmodell**.

Es ist keine Entity im klassischen Sinne, weil es beispielsweise:

- keine Datenbank-ID besitzt,
- keine Beziehungen zu anderen Objekten hat,
- nicht von Entity Framework verwaltet wird,
- als eine zusammenhängende JSON-Konfiguration gespeichert wird.

Das ist völlig legitim.

## Entities müssen nicht zwingend den gesamten Laufzeitzustand repräsentieren

Eine Entity beschreibt normalerweise eine fachliche Identität, zum Beispiel:
```plaintext
AthleteEntity
    = ein bestimmter Athlet mit Id

AttemptEntity
    = ein bestimmter Versuch mit Id

EventEntity
    = ein bestimmtes Event
```

Dagegen ist `CurrentEvent` möglicherweise nicht das Event selbst, sondern der **aktuell geöffnete Anwendungskontext**:
```plaintext
CurrentEventContext
    = welches Event ist aktuell geöffnet?
    = wo liegt dessen Datenbank?
    = welcher EventService ist aktiv?
```

Das sind Laufzeitinformationen. Sie müssen nicht zwingend eine Datenbank-Entity sein.

## Dein eigentliches Ziel

Du möchtest:
```plaintext
UI-Änderung
    → Service
    → Änderung am zentralen Objekt
    → sofortige Persistierung
    → Benachrichtigung der UI
```

Das ist ein gutes Ziel. Die wichtige Regel lautet:

> Das ViewModel darf nicht direkt ein persistierbares Objekt verändern und anschließend selbst entscheiden, ob gespeichert wird.

Stattdessen sollte der Service die Änderung und das Speichern kapseln.

## Beispiel für App-Einstellungen

Aktuell ist folgende Verwendung problematisch:
```csharp
_appSettingsService.CurrentSettings.BaseDirectory = selectedPath;
await _appSettingsService.SaveSettingsAsync();
```

Das ViewModel verändert das Objekt direkt. Besser wäre:
```csharp
public interface IAppSettingsService
{
    AppSettingsModel CurrentSettings { get; }

    Task LoadSettingsAsync();
    Task SetBaseDirectoryAsync(string baseDirectory);
}
```

Der Service übernimmt Änderung und Persistierung:
```csharp
public async Task SetBaseDirectoryAsync(string baseDirectory)
{
    if (string.IsNullOrWhiteSpace(baseDirectory))
    {
        return;
    }

    CurrentSettings.BaseDirectory = baseDirectory;

    await SaveSettingsAsync();
}
```

Das ViewModel ruft dann nur noch den Service auf:
```csharp
await _appSettingsService.SetBaseDirectoryAsync(selectedPath);
```

Damit ist sichergestellt, dass keine Änderung vergessen wird zu speichern.

## Dasselbe gilt für Events

Wenn `EventEntity` dein zentrales Eventobjekt sein soll, kann der `EventService` dieses Objekt besitzen:
```csharp
private EventEntity? _currentEvent;

public EventEntity? CurrentEvent => _currentEvent;
```

Änderungen sollten aber über Methoden des Services erfolgen:
```csharp
Task RenameCurrentEventAsync(string eventName);
Task SetEventPathAsync(string eventPath);
```

Beispiel:
```csharp
public async Task RenameCurrentEventAsync(string eventName)
{
    if (_currentEvent is null ||
        string.IsNullOrWhiteSpace(eventName))
    {
        return;
    }

    _currentEvent.EventName = eventName;

    await SaveCurrentEventAsync();

    CurrentEventChanged?.Invoke(this, EventArgs.Empty);
}
```

Das ViewModel kennt dann weder Speicherformat noch Datenbankdetails:
```csharp
await _eventService.RenameCurrentEventAsync(NewEventName);
```

## Sinnvolle Zielarchitektur für dein Projekt
```plaintext
UI
    └── EventSettingsViewModel
            └── ruft Services auf
            └── enthält UI-Zustand

Services
    ├── EventService
    │       └── besitzt aktuellen Event-Kontext
    │       └── ändert und speichert Events
    │
    └── AppSettingsService
            └── besitzt AppSettingsModel
            └── lädt und speichert JSON-Konfiguration

Datenobjekte
    ├── AppSettingsModel
    │       └── persistierte globale Anwendungseinstellungen
    │
    ├── EventEntity
    │       └── persistierte Eventdaten
    │
    ├── AthleteEntity
    │       └── persistierte Athletendaten
    │
    └── AttemptEntity
            └── persistierte Versuchsdaten

UI-Modelle
    ├── AthleteModel
    ├── AttemptModel
    └── optional EventSettingsUiModel
```

## Sollten alle Daten direkt persistent sein?

Wenn das deine fachliche Anforderung ist: ja. Dann sollte jede Änderung über einen zuständigen Service laufen und dort sofort gespeichert werden.

Aber daraus folgt nicht:
```plaintext
Alles Persistierte muss eine Entity sein
```

Sondern eher:
```plaintext
Alles Persistierte braucht einen zuständigen Persistenzmechanismus
```

Beispiele:
```plaintext
AppSettingsModel → JSON-Datei über AppSettingsService

EventEntity      → event.db über EventService/Repository

AthleteEntity    → event.db über AthleteService/Repository

AttemptEntity    → event.db über AttemptService/Repository
```

## Meine Empfehlung

Für dein Projekt würde ich diese Begriffe verwenden:

- `AppSettingsModel`: globale JSON-Konfiguration
- `EventEntity`: Eventdaten in der Eventdatenbank
- `AthleteEntity`: Athletdaten in der Eventdatenbank
- `AttemptEntity`: Versuchsdaten in der Eventdatenbank
- `EventSettingsViewModel`: UI-Zustand und UI-Befehle
- `EventService`: aktuelles Event, Lebenszyklus und Speicherung
- `AppSettingsService`: globale Einstellungen und Speicherung

`EventSettingsModel` kannst du entfernen, wenn `EventEntity` künftig das zentrale Eventobjekt ist.

Der entscheidende Verbesserungsschritt ist jedoch nicht die Umbenennung, sondern das Kapseln der Änderungen:
```plaintext
Nicht:
ViewModel verändert Model direkt und speichert irgendwann

Sondern:
ViewModel ruft Service auf
Service verändert Daten
Service speichert sofort
Service benachrichtigt ViewModels
```

___

## :bust_in_silhouette:
Erstelle mir einen Fahrplan. Um was sollte ich mir zuerst kümmern? AppSettigns EventSettigns oder AthleteSettings  / Entsprehcnede Services etc
## :speech_balloon: GitHub Copilot

1. IAppSettingsService.cs Zeilen 1–80 lesen :white_check_mark:
1. AppSettingsService.cs Zeilen 1–120 lesen :white_check_mark:
1. IEventService.cs Zeilen 1–80 lesen :white_check_mark:
1. IAthleteService.cs Zeilen 1–100 lesen :white_check_mark:
1. MainViewModel.cs Zeilen 1–210 lesen :white_check_mark:
## Empfohlene Reihenfolge

Nicht mit `AthleteSettings` beginnen. Athleten und Versuche gehören zu einem geöffneten Event. Deshalb sollte zuerst geklärt sein, **wo globale Einstellungen und der aktuelle Event-Kontext leben**.
```plaintext
1. Architektur und Begriffe festlegen
2. AppSettings stabilisieren
3. EventService vollständig machen
4. EventSettingsViewModel anbinden
5. Athlete-/Attempt-Persistenz umsetzen
6. Kamera- und Aufnahmefunktionen darauf ausrichten
7. Tests und Aufräumen
```

---

## 1. Grundstruktur festlegen

Vor dem weiteren Programmieren diese Verantwortlichkeiten festlegen:

| Bereich | Verantwortlich für |
|---|---|
| `AppSettingsService` | globale Anwendungseinstellungen und `settings.json` |
| `EventService` | aktuelles Event, Erzeugen, Laden und Schließen |
| `EventEntity` | persistierbare Eventdaten |
| `AthleteService` | Athleten und Versuche im aktuellen Event |
| ViewModels | UI-Zustand, Commands und UI-Benachrichtigungen |
| Datenbank/JSON | dauerhafte Speicherung |

Wichtiges Prinzip:
```plaintext
ViewModel
    → ruft Service auf

Service
    → ändert Daten
    → speichert Daten
    → löst Änderungsereignis aus

ViewModel
    → aktualisiert die UI
```

Ein ViewModel sollte nicht selbst `SaveAsync()` entscheiden müssen.

---

# Phase 1: `AppSettings` zuerst

`AppSettings` ist die Grundlage für den Eventpfad:
```csharp
AppSettingsModel.BaseDirectory
```

Der `EventService` benötigt diese Einstellung, um ein Event anzulegen. Deshalb sollte `AppSettings` vor `EventSettings` stabilisiert werden.

### Aufgaben

1. `AppSettingsModel` behalten.
2. `AppSettingsService` als Singleton behalten.
3. Direkte Änderungen an `CurrentSettings` vermeiden.
4. Änderungsmethoden im Service anbieten.
5. Jede Änderung direkt speichern.
6. Laden beim Programmstart zuverlässig abwarten.

Das aktuelle Interface:
```csharp
public interface IAppSettingsService
{
    AppSettingsModel CurrentSettings { get; }

    Task LoadSettingsAsync();
    Task SaveSettingsAsync();
}
```

sollte später eher in diese Richtung gehen:
```csharp
public interface IAppSettingsService
{
    AppSettingsModel CurrentSettings { get; }

    event EventHandler? SettingsChanged;

    Task LoadSettingsAsync();
    Task SetBaseDirectoryAsync(string baseDirectory);
    Task SetMotionSettingsAsync(
        double pixelThreshold,
        int historyFramesCount,
        double varianceThreshold);
}
```

Beispiel:
```csharp
public async Task SetBaseDirectoryAsync(string baseDirectory)
{
    if (string.IsNullOrWhiteSpace(baseDirectory))
    {
        return;
    }

    CurrentSettings.BaseDirectory = baseDirectory;

    await SaveSettingsAsync();

    SettingsChanged?.Invoke(this, EventArgs.Empty);
}
```

Im ViewModel wird dann nicht mehr direkt verändert:
```csharp
await _appSettingsService.SetBaseDirectoryAsync(selectedPath);
```

### Zusätzlich korrigieren

Im `MainViewModel` wird aktuell ein asynchroner Vorgang im Konstruktor gestartet:
```csharp
_appSettingsService.LoadSettingsAsync();
```

Das wird nicht abgewartet. Besser ist ein expliziter Initialisierungsschritt, zum Beispiel:
```csharp
public async Task InitializeAsync()
{
    await _appSettingsService.LoadSettingsAsync();
}
```

Dieser sollte beim Erzeugen der Hauptansicht aufgerufen werden, bevor Event- und Kameraoperationen möglich sind.

---

# Phase 2: `EventService` fertigstellen

Erst wenn die globalen Einstellungen zuverlässig geladen sind, sollte der Eventlebenszyklus umgesetzt werden.

Der `EventService` darf das aktuelle Event besitzen:
```csharp
private EventEntity? _currentEvent;

public EventEntity? CurrentEvent => _currentEvent;
```

### Die drei zentralen Operationen

#### Neues Event
```plaintext
Eventname prüfen
    → Eventpfad aus AppSettings bestimmen
    → EventEntity erstellen
    → Verzeichnisse anlegen
    → event.db initialisieren
    → CurrentEvent setzen
    → CurrentEventChanged auslösen
```

#### Event laden
```plaintext
Eventpfad prüfen
    → event.db prüfen
    → EventEntity laden
    → CurrentEvent setzen
    → CurrentEventChanged auslösen
```

#### Event schließen
```plaintext
CurrentEvent speichern, falls erforderlich
    → CurrentEvent = null
    → EventClosed auslösen
    → CurrentEventChanged auslösen
```

Dabei sollte genau festgelegt werden, wann welches Event ausgelöst wird. Für den Anfang reicht wahrscheinlich:
```csharp
CurrentEventChanged
```

Zusätzliche Events wie `EventCreated`, `EventLoaded` und `EventClosed` kannst du später behalten, wenn verschiedene Komponenten unterschiedlich reagieren müssen.

### Wichtig

Die Änderung von `CurrentEvent` darf ausschließlich im `EventService` erfolgen:
```csharp
EventEntity? CurrentEvent { get; }
```

Nicht:
```csharp
EventEntity? CurrentEvent { get; set; }
```

---

# Phase 3: `EventSettingsViewModel` anbinden

Danach sollte `EventSettingsViewModel` vollständig auf `EventService` reagieren.

Es sollte:

- `EventName` anzeigen,
- `EventPath` anzeigen,
- `HasEventContext` anzeigen,
- neues Event erstellen,
- Event laden,
- Event schließen,
- Änderungen über Services ausführen.

Es sollte nicht selbst das Entity verwalten.

Beispielhafte Zuständigkeit:
```plaintext
EventSettingsViewModel
    ├── NewEventCommand
    ├── LoadEventCommand
    ├── CloseEventCommand
    ├── EventName für UI
    ├── EventPath für UI
    └── reagiert auf CurrentEventChanged
```

Die Event-Abonnierung gehört eher in `EventSettingsViewModel` als in `MainViewModel`, da die Eventanzeige dort stattfindet.

Die Registrierung in `MainViewModel`:
```csharp
_eventService.CurrentEventChanged += OnEventCurrentEventChanged;
```

kann entfernt werden, wenn `MainViewModel` selbst keine Reaktion auf Eventwechsel benötigt.

---

# Phase 4: Athleten und Versuche

Erst jetzt sollten `AthleteService` und `AttemptService` vollständig umgesetzt werden.

Der Grund:
```plaintext
AthleteEntity und AttemptEntity
    gehören zum aktuellen Event

Ohne CurrentEvent
    ist nicht klar, welche event.db verwendet wird
```

## Empfohlene Services

Entweder ein gemeinsamer Service:
```csharp
IAthleteService
```

oder getrennt:
```plaintext
IAthleteService
IAttemptService
```

Für dein Projekt reicht zunächst wahrscheinlich ein gemeinsamer `IAthleteService`, der auch Versuche verwaltet.

### Aufgaben des `AthleteService`

- aktuellen Eventkontext prüfen,
- `EventDbContext` für das aktuelle Event verwenden,
- Athleten laden,
- Athleten hinzufügen,
- Athleten ändern,
- Athleten löschen,
- Versuche hinzufügen,
- Versuche ändern,
- Versuche löschen,
- jede Änderung sofort speichern.

Das aktuelle Interface ist noch sehr klein:
```csharp
public interface IAthleteService
{
    Task<List<AthleteEntity>> GetAllAthletesAsync();
    Task<AthleteEntity> AddAthleteAsync(AthleteEntity athleteEntity);
    Task DeleteAthleteAsync(int athleteId);
}
```

Später werden vermutlich noch Methoden wie diese benötigt:
```csharp
Task UpdateAthleteAsync(AthleteEntity athlete);
Task<AttemptEntity> AddAttemptAsync(
    int athleteId,
    AttemptEntity attempt);
Task DeleteAttemptAsync(int attemptId);
```

Das `AthleteManagementViewModel` darf weiterhin `AthleteModel` und `AttemptModel` für die UI verwenden. Das ist bei vielen UI-Elementen sinnvoll:
```plaintext
AthleteEntity
    → Datenbank

AthleteModel
    → UI

AttemptEntity
    → Datenbank

AttemptModel
    → UI
```

Beim Speichern wird das UI-Modell über den Service in eine Entity oder einen Änderungsbefehl übersetzt.

---

# Phase 5: `EventDbContext` prüfen

Dein `EventDbContext` verwendet den Pfad aus dem aktuellen Event:
```csharp
var eventPath = _eventService.CurrentEvent?.EventPath;
```

Das ist grundsätzlich möglich, aber wichtig ist:

> Der `DbContext` darf erst erzeugt werden, nachdem `CurrentEvent` gesetzt wurde.

Die Reihenfolge muss also sein:
```plaintext
EventService.LoadEventAsync(...)
    → CurrentEvent setzen

Danach:
EventDbContextFactory.CreateDbContext()
```

Nicht umgekehrt. Sonst wird der Kontext möglicherweise ohne korrekten Datenbankpfad erstellt.

---

# Konkrete Prioritätenliste

## Sofort

1. `EventSettingsModel` vollständig durch `EventEntity` ersetzen, falls das deine endgültige Entscheidung ist.
2. Ungenutzte `using`-Direktiven entfernen.
3. Direkte Änderungen an `CurrentSettings` aus ViewModels entfernen.
4. `AppSettingsService` um konkrete Änderungsmethoden erweitern.
5. `LoadSettingsAsync()` beim Programmstart korrekt abwarten.

## Danach

6. `EventService.CreateNewEventAsync()` fertigstellen.
7. `EventService.LoadEventAsync()` implementieren.
8. `EventService.CloseEventAsync()` implementieren.
9. `CurrentEventChanged` zuverlässig auslösen.
10. `EventSettingsViewModel` an diese Events anbinden.
11. Eventlogik aus `MainViewModel` entfernen, sofern dort nicht benötigt.

## Anschließend

12. `EventDbContext` nur bei geöffnetem Event erzeugen.
13. `AthleteService` auf den aktuellen Eventkontext ausrichten.
14. Athleten laden und speichern.
15. Versuche laden und speichern.
16. UI-Modelle und Entities sauber synchronisieren.
17. Sofortige Speicherung nach jeder Änderung testen.

---

## Zielbild
```plaintext
AppSettingsService
    └── settings.json
        └── globale Anwendungseinstellungen

EventService
    └── EventEntity
        └── aktuelles Event und event.db

AthleteService
    └── AthleteEntity
    └── AttemptEntity
        └── Daten der aktuellen event.db

ViewModels
    └── UI-Zustand
    └── Commands
    └── PropertyChanged
```

Die wichtigste Reihenfolge ist daher:
```plaintext
AppSettings
    → EventService
        → EventSettingsViewModel
            → AthleteService
                → Athlete-/Attempt-ViewModels
```

`AppSettings` zuerst, weil es den Speicherort liefert. `EventService` danach, weil Athleten und Versuche ohne ein geöffnetes Event keinen gültigen Datenbankkontext besitzen.
