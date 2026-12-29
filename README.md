<div align="center">

<img src="site/logo.svg" width="88" alt="">

# Nébulou

**Nébulou, votre animal qui vous suit partout**

[Télécharger](https://github.com/Nebuliris/nebulou/releases/latest) · [Essayer dans le navigateur](https://nebulou.nebuliris.fr/demo.html) · [Site](https://nebulou.nebuliris.fr) · [Aide](https://nebulou.nebuliris.fr/aide.html)

<img src="docs/images/demo.gif" width="640" alt="Un chat roux court derrière le pointeur, donne des coups de patte et roule en boule">

</div>

Un petit animal animé suit votre souris sous Windows, Mac et Linux, et réagit à vos gestes.

- **Gratuit** : les 16 animaux sont inclus, sans compte ni publicité.
- **Hors ligne** : l'application ne se connecte jamais à Internet.
- **Réglable** : pelage, yeux, contour, taille, et chaque réaction peut être désactivée.
- **Ouvert** : vous pouvez [créer votre propre animal](docs/FORMAT.md) avec un simple fichier texte.

## Les animaux

![Les 16 animaux : quatre chats, trois chiens, deux araignées, un lapin, une souris, un hamster, un renard, un tigre, un ours et un panda](docs/images/animaux.png)

## Leurs réactions

![Huit réactions : courir, taper, s'accrocher, rouler, aimer les caresses, voir des étoiles, répondre au volume et dormir](docs/images/reactions.png)

## L'application

![La fenêtre de Nébulou sous Windows : le choix de l'animal à gauche, l'aperçu au centre et les réglages à droite](docs/images/application.png)

## Télécharger

Les fichiers sont dans la [dernière version publiée](https://github.com/Nebuliris/nebulou/releases/latest).

| Système | Fichier | Remarque |
| --- | --- | --- |
| Windows 10 et 11 | `Nebulou.exe` | rien à installer |
| Mac, macOS 11 ou plus récent | `Nebulou-mac.zip` | Intel et Apple Silicon |
| Ubuntu 22.04, Debian 12 et plus récents | `Nebulou-linux-x64.deb` | session X11 |
| Autres Linux 64 bits | `Nebulou-linux-x64.tar.gz` | session X11, GTK 3 |

L'application n'est pas signée, le système demande donc une confirmation au premier lancement :

- **Windows** : « Informations complémentaires », puis « Exécuter quand même ».
- **Mac** : fermez le message, puis Réglages Système, Confidentialité et sécurité, « Ouvrir quand même ».

> [!NOTE]
> Sous Wayland, Linux cache la position de la souris : l'animal ne la suit qu'au-dessus de certains logiciels. Une session X11 règle le problème.
> Le repère de clic, le choix du raccourci et l'absence dans les captures d'écran n'existent que sous Windows.

## Utiliser l'application sous Windows

- `Ctrl + Alt + C` met l'animal en pause ou le ramène. Le raccourci se change dans les réglages.
- Fermer la fenêtre laisse l'animal actif. L'icône près de l'horloge permet de la rouvrir ou de quitter.
- Pour ajouter un animal, déposez son fichier `.animal` sur la fenêtre.

Le projet s'appelait Chat Curseur jusqu'à la version 2.2. Nébulou reprend ses réglages au premier lancement.

## Le site

[![La démo du site, avec un panda](docs/images/demo-site.png)](https://nebulou.nebuliris.fr/demo.html)

[nebulou.nebuliris.fr](https://nebulou.nebuliris.fr) présente l'application et permet de jouer avec les animaux, à la souris ou au doigt. Il n'a ni cookie ni outil de suivi.

Il est entièrement statique : ouvrez [`site/index.html`](site/index.html) dans un navigateur, ou envoyez le contenu du dossier `site/` chez n'importe quel hébergeur. [`serveur/docker-compose.yml`](serveur/docker-compose.yml) montre comment le servir avec Docker.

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
| `docs/` | le format des animaux et les images de cette page |
| `src/` | l'application Windows, en C# |
| `src/mac/`, `src/linux/` | les versions Mac (Objective-C) et Linux (C) |
| `src/commun/` | ce que Mac et Linux partagent |
| `site/`, `serveur/` | le site, prêt à mettre en ligne, et son fichier Docker |
| `outils/`, `tests/` | la construction du site et les tests |

## Auteurs

Fait par [Nebuliris](https://nebuliris.fr), avec [Claude](https://claude.com/claude-code) d'Anthropic comme co-auteur.

## Soutenir le projet

Nébulou est gratuit. Si l'application vous plaît, vous pouvez [me faire un don](https://buymeacoffee.com/nebuliris)

## Licences

Nébulou est sous licence MIT : voir [`LICENSE`](LICENSE). Vous pouvez le réutiliser et le modifier, en gardant la mention « Copyright (c) 2026 Nebuliris ».

La version Linux contient [QuickJS](https://bellard.org/quickjs/), sous licence MIT : voir [`src/linux/LICENCE-QuickJS.txt`](src/linux/LICENCE-QuickJS.txt).

Le site utilise les polices Bagel Fat One et Nunito, et les applications Windows et Mac contiennent Bagel Fat One. Elles sont sous licence SIL Open Font : voir [`LICENCE-BagelFatOne.txt`](site/polices/LICENCE-BagelFatOne.txt) et [`LICENCE-Nunito.txt`](site/polices/LICENCE-Nunito.txt).
