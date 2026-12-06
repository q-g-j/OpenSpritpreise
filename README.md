# OpenSpritpreise
Copyright 2024 Jann Emken

Entwicklung mit Unterstützung von Claude Code (Anthropic); das jeweils
verwendete Modell steht in der Co-authored-by-Zeile der Commits.

### Beschreibung
Eine plattformübergreifende App zur Anzeige von Tankstellen und Spritpreisen in der Nähe (beschränkt auf Deutschland).

In-App-Texte sind nur auf Deutsch.

Benötigt einen persönlichen API-Key von [Tankerkönig.de](http://tankerkoenig.de/). Dieser kann kostenlos [hier](https://creativecommons.tankerkoenig.de/) bezogen werden und muss einmalig in den App-Einstellungen hinterlegt werden.

Der Ort kann optional auf einer Karte gewählt werden.<br/>
In den Android- und iOS-Versionen kann der Standortdienst zur Ermittlung der aktuellen Position genutzt werden.

Sowohl für die Kartenpositionierung als auch nach dem Standortdienst wird die Suche über Koordinaten und nicht über die angezeigte Adresse durchgeführt.

### Unterstützte Plattformen

|Projekt|Beschreibung|
|-|-|
|OpenSpritpreise.Desktop|Windows, Linux, MacOS|
|OpenSpritpreise.Android|Android-Geräte|
|OpenSpritpreise.iOS|iPhone / iPad|
|OpenSpritpreise.Browser|Plattformunabhängige WebAssembly-App|

### Downloads

Fertige Binaries hängen am [letzten Release](https://github.com/q-g-j/OpenSpritpreise/releases/latest):

|Datei|Plattform|
|-|-|
|`com.qgjsoft.OpenSpritpreise-Signed.apk`|Android, alle CPU-Architekturen|
|`com.qgjsoft.OpenSpritpreise-arm64-v8a-Signed.apk`|Android ARM 64 Bit|
|`com.qgjsoft.OpenSpritpreise-armeabi-v7a-Signed.apk`|Android ARM 32 Bit|
|`com.qgjsoft.OpenSpritpreise-x86_64-Signed.apk`|Android x86 64 Bit|
|`com.qgjsoft.OpenSpritpreise-x86-Signed.apk`|Android x86 32 Bit|
|`win-x64.zip` / `win-x86.zip`|Windows 64/32 Bit, .NET-Runtime inklusive|
|`OpenSpritpreise-x86_64.AppImage`|Linux 64 Bit (32 Bit wird von .NET nicht unterstützt)|

### Technische Details

In C# mit .NET 10 und dem GUI-Framework [AvaloniaUI](https://github.com/AvaloniaUI/Avalonia) (Version 12) geschrieben.

Das verwendete Projekttemplate ist ```avalonia.xplat``` ([Link](https://github.com/AvaloniaUI/avalonia-dotnet-templates)). Damit lässt sich derselbe Programmcode (in diesem Projekt: ```OpenSpritpreise/OpenSpritpreise.csproj```) auf verschiedenen Plattformen ausführen (siehe [Unterstützte Plattformen](#unterstützte-plattformen)). Die Browser-Version hat leider noch einige kleinere Fehler: in mobilen Browsern kann es bei der Tastatureingabe zu Problemen kommen.

Die App ist nach dem MVVM-Muster implementiert und nutzt die Source-Code-Generatoren von [CommunityToolkit.Mvvm](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/).

Für die Navigation zwischen den Views wird eine Kombination aus dem [ViewLocator](https://docs.avaloniaui.net/docs/concepts/view-locator) von Avalonia und einem Navigation-Service verwendet.

Die meisten Klasseninstanzen (inklusive Views, ViewModels und Services) werden über Dependency Injection aufgelöst. Dafür wird der Dependency-Injection-Service von Microsoft verwendet.

Als Mapping-Dienst wurde OpenStreetMap gewählt, da für die Integration keine API-Keys nötig sind. Die Einbindung erfolgt über ein Control aus dem Paket [Mapsui.Avalonia](https://github.com/Mapsui/Mapsui); da die veröffentlichten Mapsui-Pakete Avalonia 12 noch nicht unterstützen, liegt ein lokaler Build (5.4.0-local) im Ordner `libs/` und wird über `nuget.config` eingebunden.

Die Browser-Version hatte anfangs Probleme, WebAPI-Aufrufe über C#-Code zu stellen, weil bestimmte Browser (zumindest Firefox) Sicherheitsbeschränkungen (["CORS"](https://developer.mozilla.org/en-US/docs/Web/HTTP/CORS?ref=rowanudell.com)) mitbringen. Um diese Einschränkung zu umgehen, werden die API-Anfragen über JavaScript gestellt. In .NET geht das über den [JS-Interop-Service](https://learn.microsoft.com/en-us/aspnet/core/blazor/javascript-interoperability/import-export-interop?view=aspnetcore-8.0).

### Versionierung

Releases tragen semantische Tags (`v<Version>`, aktuell v1.1.0); die Versionsnummer steht zentral in `Directory.Build.props` und wird in den App-Einstellungen angezeigt.