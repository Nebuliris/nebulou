# Nébulou

**Nébulou, votre animal qui vous suit partout**

Site et démo : [nebulou.nebuliris.fr](https://nebulou.nebuliris.fr)

Un petit animal animé suit votre souris sous Windows, Mac et Linux, et réagit à vos gestes. L'application est gratuite, sans compte et sans connexion à Internet. Un site en français permet de la découvrir et de jouer avec les animaux dans le navigateur.

Le projet s'appelait Chat Curseur jusqu'à la version 2.2. Nébulou reprend ses réglages au premier lancement.

## Télécharger

Les fichiers sont dans la [dernière version publiée](https://github.com/Nebuliris/nebulou/releases/latest).

| Système | Fichier | Remarque |
| --- | --- | --- |
| Windows 10 et 11 | `Nebulou.exe` | rien à installer |
| Mac, macOS 11 ou plus récent | `Nebulou-mac.zip` | Intel et Apple Silicon ; au premier lancement : Réglages Système, Confidentialité et sécurité, Ouvrir quand même |
| Ubuntu 22.04, Debian 12 et plus récents | `Nebulou-linux-x64.deb` | session X11 |
| Autres Linux 64 bits | `Nebulou-linux-x64.tar.gz` | session X11, GTK 3 |

Sous Wayland, Linux cache la position de la souris : l'animal ne la suit qu'au-dessus de certains logiciels. Le repère de clic, le choix du raccourci et l'absence dans les captures d'écran n'existent que sous Windows.

## Utiliser l'application sous Windows

Double-cliquez sur [`site/telechargement/Nebulou.exe`](site/telechargement/Nebulou.exe). Il n'y a rien à installer. L'application n'est pas signée : au premier lancement, Windows peut demander une confirmation (« Informations complémentaires », puis « Exécuter quand même »).

- `Ctrl + Alt + C` met l'animal en pause ou le ramène. Le raccourci se change dans les réglages.
- Fermer la fenêtre laisse l'animal actif. L'icône près de l'horloge permet de la rouvrir ou de quitter.
- Pour ajouter un animal, déposez son fichier `.animal` sur la fenêtre.

## Voir le site

Ouvrez [`site/index.html`](site/index.html) dans un navigateur. Le site est entièrement statique : pour le mettre en ligne, envoyez le contenu du dossier `site/` chez n'importe quel hébergeur.

## Construire

La version Windows se compile avec l'outil fourni avec Windows. Le site a besoin de Node.js.

```powershell
.\build.cmd
node outils/construire-site.mjs
```

La seconde commande copie dans le site les animaux, les animations et l'application. Relancez-la après chaque modification de l'un d'eux.

Les versions Mac et Linux partagent le moteur du site et `src/commun/bureau.js`. GitHub Actions les construit et les essaie (`.github/workflows/construire.yml`). À la main :

```sh
bash src/mac/construire.sh                        # sur un Mac
docker build -t nebulou-linux src/linux      # Linux
docker run --rm -v "$PWD:/p" -w /p nebulou-linux sh src/linux/construire.sh
docker run --rm -v "$PWD:/p" -w /p nebulou-linux bash src/linux/essayer.sh
```

## Tester

```powershell
node --test
.\Nebulou.exe --test sortie-tests.log
.\Nebulou.exe --parite parite.log
node tests/parite.mjs parite.log
.\Nebulou.exe --mesure mesure.log
```

- `node --test` contrôle le moteur, les 16 animaux dans les 8 directions et les liens du site.
- `--test` contrôle l'application : précision du clic, fichiers abîmés, réglages.
- `--parite` vérifie que l'application et le site dessinent la même chose.
- `--mesure` relève l'utilisation du processeur.

## Organisation

| Dossier | Contenu |
| --- | --- |
| `animaux/`, `animations.json` | les données communes à l'application et au site |
| `docs/FORMAT.md` | le format des animaux |
| `src/` | l'application Windows, en C# |
| `src/mac/`, `src/linux/` | les versions Mac (Objective-C) et Linux (C) |
| `src/commun/` | ce que Mac et Linux partagent |
| `site/` | le site, prêt à mettre en ligne |
| `outils/`, `tests/` | la construction du site et les tests |

## Licences

Nébulou est sous licence MIT : voir [`LICENSE`](LICENSE). Vous pouvez le réutiliser et le modifier, en gardant la mention « Copyright (c) 2026 Nebuliris ».

La version Linux contient [QuickJS](https://bellard.org/quickjs/), sous licence MIT : voir [`src/linux/LICENCE-QuickJS.txt`](src/linux/LICENCE-QuickJS.txt).

Le site utilise Figtree, sous licence SIL Open Font : voir [`site/polices/LICENCE-Figtree.txt`](site/polices/LICENCE-Figtree.txt).
