# Chat Curseur

Un petit animal qui suit la souris sur tout le bureau Windows. Gratuit, hors ligne, rien à installer.

- **Lancer** : double-clic sur `ChatCurseur.exe`. Les réglages s'ouvrent au premier lancement.
- **Pause** : Ctrl + Alt + C.
- **Réglages et Quitter** : icône près de l'horloge, ou relancer `ChatCurseur.exe` pour ouvrir les réglages.
- **Recompiler** : quitter l'application puis lancer `build.cmd`.

Les réglages sont gardés dans `reglages.txt`, à côté de l'application.

Le code est dans `src` : `Engine.cs` (comportement), `PetRenderer.cs` (dessins), `App.cs` (fenêtre),
`Native.cs` (Windows), `SettingsWindow.cs` (réglages), `Sounds.cs` (sons).
Contrôles : `ChatCurseur.exe --test resultat.txt` et `ChatCurseur.exe --planche poses.png`.
