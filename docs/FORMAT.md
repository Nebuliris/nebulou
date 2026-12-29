# Format des animaux

Un fichier `.animal` est un texte JSON encodé en UTF-8, de 256 Ko au maximum. Il ne contient que des nombres, des couleurs et du texte : l'application n'y exécute jamais rien. L'application et le site lisent les mêmes fichiers, rangés dans [`animaux/`](../animaux).

Pour créer un animal, copiez-en un, changez `id` et `nom`, modifiez les valeurs, puis déposez le fichier sur la fenêtre de Chat Curseur. Si une valeur ne convient pas, l'application dit laquelle.

## Champs principaux

| Champ | Valeur |
| --- | --- |
| `format` | `"chat-curseur/animal"` |
| `version` | `1` |
| `id` | de 1 à 40 lettres minuscules, chiffres ou tirets |
| `nom` | 80 caractères au maximum |
| `famille` | `chats`, `chiens`, `araignees`, `petits` ou `sauvages` |
| `auteur` | facultatif |
| `espece` | `quadrupede` ou `araignee` |

Les longueurs sont dans une unité commune : un animal assis mesure environ 100 unités de haut. Les angles sont en degrés.

## `corps` et `tete` (obligatoires)

| Champ | Limites | Rôle |
| --- | --- | --- |
| `corps.longueur` | 10 à 70 | distance entre la croupe et le poitrail |
| `corps.croupe`, `corps.poitrail` | 5 à 30 | rayon de l'arrière et de l'avant |
| `corps.pattes` | 2 à 30 | hauteur des pattes |
| `corps.epaisseur` | 1,5 à 12 | rayon des pattes |
| `corps.ecart` | 2 à 20 | écart entre les pattes |
| `corps.chaussette` | 0 à 1 | part de la patte dans la couleur `pattes` ; 0 garde la valeur habituelle, 0,45 |
| `corps.envergure`, `corps.genou` | 15 à 70, 0 à 40 | araignées seulement, obligatoires pour elles |
| `tete.rayon` | 8 à 32 | taille de la tête |
| `tete.largeur` | 0,8 à 1,4 | facultatif, 1,1 |
| `tete.avant`, `tete.haut` | 0 à 30, 0 à 40 | position par rapport au poitrail |

## `yeux` (obligatoire)

| Champ | Limites | Rôle |
| --- | --- | --- |
| `taille` | 1 à 14 | rayon |
| `ecart` | 5 à 70 | angle entre le milieu du visage et chaque œil |
| `hauteur` | -40 à 50 | angle vertical |
| `pupille` | 0,2 à 1 | facultatif, 0,62 |
| `fente` | 0,2 à 1 | largeur de la pupille ; facultatif, 1 (ronde) |
| `cercle` | `true` / `false` | contour autour de l'œil ; facultatif, `true` |
| `fondSombre` | `true` / `false` | facultatif, `false` |
| `autres` | 6 au maximum | yeux en plus : `[angle horizontal, angle vertical, rayon]` |

## Parties facultatives

| Champ | Contenu |
| --- | --- |
| `oreilles` | `forme` (`pointues`, `rondes`, `longues`, `tombantes`), `taille` 2 à 20, `longueur` 1 à 45, `elevation` 0 à 85, `ouverture` 0 à 2, `azimut` 30 à 150 (facultatif, 90) |
| `museau` | `taille` 2 à 18, `saillie` 0 à 20, `elevation` -45 à 20, et en option `largeur` 0,6 à 2, `nez` 0 à 8, `couleur` |
| `queue` | `forme` (`fine`, `touffue`, `courte`, `boucle`, `aucune`), `longueur` 1 à 70, `epaisseur` 1 à 16, et en option `pointe` 0 à 0,95 (part colorée avec `bout`), `bout` 0 à 9, `anneaux` |
| `ventre` | 0 à 90, étendue de la zone claire |
| `crochets` | 0 à 12 |
| `moustaches` | `true` / `false` |
| `motifs` | 12 au maximum, voir ci-dessous |
| `animations` | voir « Animations » |

Un motif indique sa `zone` (`corps` ou `tete`), son `type` et, s'il le faut, sa `couleur`.

- `rayures` : `epaisseur` 0,5 à 10. Sur le corps, ajoutez `nombre` 1 à 10 et `angle` 5 à 170.
- `tache` : `rayon` 2 à 85 et `azimut` -180 à 180. Sur le corps, ajoutez `u` 0 à 1, de la croupe au poitrail ; sur la tête, `elevation` -90 à 90.

## `couleurs` et `cri` (obligatoires)

Les couleurs s'écrivent `#RRVVBB`. `pelage` et `yeux` sont obligatoires. `clair`, `interieur`, `motif`, `nez`, `tete`, `pattes`, `membres`, `oreilles`, `queue` et `bout` sont facultatives.

`cri` contient `texte` (14 caractères au maximum, affiché dans la bulle), `type` (`miaou`, `ouaf`, `couic`, `grr`, `tic`) et `hauteur` (0,3 à 3, facultatif) pour un son plus grave ou plus aigu.

Ajoutez `son` pour utiliser un vrai enregistrement à la place du son fabriqué. Les noms possibles sont ceux des fichiers du dossier [`sons/`](../sons), sans `.wav` : par exemple `"son": "chat-noir"`. `type` reste obligatoire.

## Animations

Les 16 animations communes sont décrites dans [`animations.json`](../animations.json). Chacune fait varier des canaux : hauteur du corps, inclinaison de la tête, position des pattes, etc. Un canal peut être :

- un nombre fixe : `4` ;
- une vague : `{ "m": milieu, "a": amplitude, "n": tours par boucle, "p": décalage, "positif": true }` ;
- des images clés : `[[0, 0], [0.4, 1], [1, 0]]`, soit `[moment, valeur]` avec un moment entre 0 et 1. Ajoutez `"lineaire"` en troisième position pour supprimer l'adoucissement.

Un animal peut remplacer certains canaux :

```json
"animations": { "assis": { "queueBat": { "m": 0, "a": 40, "n": 2 } } }
```

Le moteur calcule les 8 directions et les transitions à partir de ces données : il n'y a aucune image à dessiner.
