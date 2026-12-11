# TidyDesk

**Range ton bureau Windows comme un écran Android.**

Des tiroirs flottants, avec un titre, une couleur et un fond, dans lesquels tu
glisses tes raccourcis. Le bureau reste un bureau — mais il devient lisible.

![statut](https://img.shields.io/badge/statut-v0.9-89B4FA)
![plateforme](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![licence](https://img.shields.io/badge/licence-MIT-A6E3A1)

---

## Installation

```powershell
irm https://raw.githubusercontent.com/devms33/TidyDesk/main/install.ps1 | iex
```

Ou télécharge `TidyDesk-win-x64.zip` depuis **[Releases](../../releases)** et
lance `TidyDesk.exe`.

**Prérequis** : Windows 10/11 en 64 bits. Le script installe le *.NET 8 Desktop
Runtime* si nécessaire (une seule fois). Aucun droit administrateur n'est
demandé pour TidyDesk lui-même.

**Désinstallation** : ferme l'application, supprime `%LOCALAPPDATA%\TidyDesk`.
Les fichiers du bureau n'ont jamais bougé.

---

## Ce que ça fait

- **Tiroirs** : titre renommable (double-clic), déplaçables, verrouillables,
  redimensionnables par les 4 côtés et les 4 coins.
- **Personnalisation** : transparence, couleur de fond, couleur d'accent,
  disposition (grille / rangée / colonne), alignement, largeur, taille des
  icônes, ombre, simple ou double clic.
- **Bande de gestion** en haut du bureau : nouveau tiroir, recherche,
  personnalisation globale, rangement (lignes, colonnes, centré), configurations,
  bascule des icônes Windows.
- **Aucun chevauchement** : le déplacement bloque au contact d'un voisin, et les
  tiroirs peuvent être collés au pixel près.
- **Recherche globale** sur tous les tiroirs. Si
  [Everything](https://www.voidtools.com/) est lancé, elle s'étend à tout
  l'ordinateur (SDK embarqué).
- **Glisser-déposer** depuis l'Explorateur, ou entre tiroirs.
- **Configurations nommées** : sauvegarde et recharge une disposition complète.
- **Multilangue** : français, anglais, espagnol.
- **Démarrage automatique** avec Windows, icône dans la zone de notification.

Les icônes natives du bureau sont masquées tant que l'application tourne, et
restaurées dès qu'elle se ferme — même après un arrêt brutal.

---

## Comment ça marche

Le bureau Windows est une seule `SysListView32` : une grille plate, sans notion
de groupe, de titre ou de zone. Aucune API publique ne permet d'y ajouter des
tiroirs.

TidyDesk contourne le problème : chaque tiroir est **une vraie fenêtre Win32**
posée sur la couche bureau, juste au-dessus de `Progman`. Deux réglages font tout
le travail :

| Astuce | Effet |
|---|---|
| `WS_EX_NOACTIVATE` | Windows « Afficher le bureau » (Win+D) ignore la fenêtre : elle ne clignote pas, ne se minimise pas |
| Ancrage au-dessus de `Progman` | Visible sur le fond d'écran, jamais au-dessus des applications, absente d'Alt+Tab |

`HWND_BOTTOM` — l'approche évidente — place la fenêtre **derrière** le fond
d'écran : elle reste `IsWindowVisible = true` et pourtant personne ne la voit.
C'est le piège qui a coûté le plus de temps au projet
([`spike/RESULTS.md`](spike/RESULTS.md)).

**Les fichiers ne quittent jamais le bureau.** L'application ne fait que les
afficher. La désinstaller remet tout exactement comme avant.

---

## Configuration

Tout est dans `%APPDATA%\TidyDesk\layout.json`, lisible et éditable à la main :

```json
{
  "settings": { "activation": "double", "language": "fr", "magnetAll": false },
  "zones": [{
    "title": "DÉVELOPPEMENT",
    "x": 56, "y": 120, "width": 360, "height": 250,
    "locked": false, "collapsed": false,
    "style": { "background": "#181822", "opacity": 0.9, "accent": "#89B4FA" },
    "layout": { "mode": "grid", "align": "start", "iconSize": 44 },
    "items": [{ "path": "C:\\Users\\moi\\Desktop\\OpenCode.lnk" }]
  }]
}
```

Les configurations nommées vivent dans `%APPDATA%\TidyDesk\presets\`.

---

## Développement

```powershell
winget install Microsoft.DotNet.SDK.8

cd src/TiroirsBureau
dotnet run
```

Publier une version :

```powershell
dotnet publish src/TiroirsBureau/TidyDesk.csproj -c Release -r win-x64 `
  --self-contained false -p:PublishSingleFile=true -o publish
```

Le workflow [`.github/workflows/release.yml`](.github/workflows/release.yml)
construit et attache l'archive à chaque tag `v*`.

### Structure

```
src/TiroirsBureau/     Application WPF
  Models/              layout.json, persistance, couleurs
  Services/            couche bureau, cache d'icônes, SDK Everything, langue
  Views/               ZoneWindow (un tiroir = une fenêtre), barre, dialogues
  Interop/             Win32, extraction d'icônes
  lib/                 Everything64.dll (SDK voidtools)
spike/                 Prototype qui a validé la couche bureau + banc mémoire
tools/                 Capture d'écran DPI-aware
```

### Mémoire

Une fenêtre WPF vide coûte déjà ~53 Mo privés. TidyDesk tourne autour de
**70–100 Mo** selon le nombre de tiroirs. Trois choix ont évité le pire :
un tiroir = une fenêtre (pas de canevas plein écran), pas d'ombre portée par
défaut, et un cache d'icônes partagé.

---

## Licence

MIT — voir [LICENSE](LICENSE).

Le fichier `lib/Everything64.dll` provient du
[SDK Everything](https://www.voidtools.com/support/everything/sdk/) de voidtools
et reste sous sa licence d'origine.
