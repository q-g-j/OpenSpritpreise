# OpenSpritpreise
Copyright 2024 Jann Emken

Entwicklung mit Unterstützung von AI; das jeweils
verwendete Modell steht in der Co-authored-by-Zeile der Commits.

### Beschreibung
Eine C# / Avalonia-basierte  plattformübergreifende App zur Anzeige von Tankstellen und Spritpreisen in der Nähe (beschränkt auf Deutschland).

Benötigt einen persönlichen API-Key von [Tankerkönig.de](http://tankerkoenig.de/). Dieser kann kostenlos [hier](https://creativecommons.tankerkoenig.de/) bezogen werden und muss einmalig in den App-Einstellungen hinterlegt werden.

Der Ort kann optional auf einer Karte gewählt werden.<br/>
In den Android- und iOS-Versionen kann der Standortdienst zur Ermittlung der aktuellen Position genutzt werden.<br/><br/>
Die iOS-Version ist nicht getestet worden und funktioniert möglicherweise nicht wie erwartet.<br/><br/>
In der Browser-Version kommt es aufgrund eines Avalonia-Bugs auf den getesteten Android-Geräten leider nach wie vor zu Problemen mit dem virtuellen Keyboard. Getestet mit Firefox und Chrome auf Android 15.<br/>
Die Android-Version ist vom Input-Bug nicht betroffen.

### Unterstützte Plattformen

|Projekt|Beschreibung|
|-|-|
|OpenSpritpreise.Desktop|Windows, Linux, MacOS|
|OpenSpritpreise.Android|Android-Geräte|
|OpenSpritpreise.iOS|iPhone / iPad (NICHT GETESTET)|
|OpenSpritpreise.Browser|Plattformunabhängige WebAssembly-App|

### Downloads

Fertige Binaries hängen am [letzten Release](https://github.com/q-g-j/OpenSpritpreise/releases):
