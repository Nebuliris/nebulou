# Chat Curseur

Un petit animal animé suit votre souris sous Windows et réagit à vos gestes. L'application est gratuite, sans compte et sans connexion à Internet. Un site en français permet de la découvrir et de jouer avec les animaux dans le navigateur.

Projet indépendant, sans lien avec le site ou l'application Cat cursor.

## Utiliser l'application

Double-cliquez sur [`site/telechargement/ChatCurseur.exe`](site/telechargement/ChatCurseur.exe). Il n'y a rien à installer. L'application n'est pas signée : au premier lancement, Windows peut demander une confirmation (« Informations complémentaires », puis « Exécuter quand même »).

- `Ctrl + Alt + C` met l'animal en pause ou le ramène. Le raccourci se change dans les réglages.
- Fermer la fenêtre laisse l'animal actif. L'icône près de l'horloge permet de la rouvrir ou de quitter.
- Pour ajouter un animal, déposez son fichier `.animal` sur la fenêtre.

## Voir le site

Ouvrez [`site/index.html`](site/index.html) dans un navigateur. Le site est entièrement statique : pour le mettre en ligne, envoyez le contenu du dossier `site/` chez n'importe quel hébergeur.

## Construire

L'application se compile avec l'outil fourni avec Windows. Le site a besoin de Node.js.

```powershell
.\build.cmd
node outils/construire-site.mjs
```

La seconde commande copie dans le site les animaux, les animations, les sons et l'application. Relancez-la après chaque modification de l'un d'eux.

## Tester

```powershell
node --test
.\ChatCurseur.exe --test sortie-tests.log
.\ChatCurseur.exe --parite parite.log
node tests/parite.mjs parite.log
.\ChatCurseur.exe --mesure mesure.log
```

- `node --test` contrôle le moteur, les 16 animaux dans les 8 directions et les liens du site.
- `--test` contrôle l'application : précision du clic, fichiers abîmés, réglages.
- `--parite` vérifie que l'application et le site dessinent la même chose.
- `--mesure` relève l'utilisation du processeur.

## Organisation

| Dossier | Contenu |
| --- | --- |
| `animaux/`, `animations.json` | les données communes à l'application et au site |
| `sons/` | les vrais sons d'animaux, en domaine public (voir `sons/CREDITS.md`) |
| `docs/FORMAT.md` | le format des animaux |
| `src/` | l'application, en C# |
| `site/` | le site, prêt à mettre en ligne |
| `outils/`, `tests/` | la construction du site et les tests |

## Licence de la police

Le site utilise Figtree, sous licence SIL Open Font : voir [`site/polices/LICENCE-Figtree.txt`](site/polices/LICENCE-Figtree.txt).
