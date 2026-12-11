# TiroirsBureau

Ranger le bureau Windows comme on range un écran Android : des **tiroirs** (zones)
avec un titre, une couleur, un fond, dans lesquels on range ses raccourcis.

> **État : v0.1 fonctionnelle.** La couche bureau est validée
> ([`spike/RESULTS.md`](spike/RESULTS.md)) et l'application tourne.
> Reste à faire : installeur, tray, multi-écran.

## Empreinte mémoire

| Version | Working set | Mémoire privée |
|---|---|---|
| Premier prototype (canevas plein écran + ombre) | 152 Mo | ~98 Mo |
| **Version actuelle (une fenêtre par tiroir)** | **~123 Mo** | **~64 Mo** |

Trois décisions ont produit ce resultat :
1. **Un tiroir = une fenêtre** — on ne paie que la surface occupée, pas un
   canevas plein écran transparent (−15 Mo).
2. **Pas d'ombre portée par défaut** — `DropShadowEffect` coûte ~11 Mo de
   mémoire privée pour un effet cosmétique. Désactivé (`style.shadow`).
3. **Icônes à taille exacte** — `SIIGBF_BIGGERSIZEOK` faisait charger du 256 px
   pour afficher du 48 px.

Le plancher de WPF sur cette machine est de ~97 Mo de working set (dont ~53 Mo
partagés avec le runtime). Descendre plus bas demanderait une réécriture native.

---

## Le problème

Le bureau Windows est une seule `SysListView32` : une grille plate, une taille
d'icône, aucune notion de groupe, de titre, de couleur ou de zone. Aucune API
publique ne permet d'y ajouter des tiroirs.

## L'approche

Une application qui affiche **sa propre couche sur le bureau** : les icônes
natives sont masquées, l'app dessine les tiroirs par-dessus le fond d'écran.

Conséquence importante : **les fichiers ne quittent jamais le bureau**.
L'application n'est qu'une vue. La désinstaller remet tout comme avant.

```
┌──────────────────────────────┐  ┌──────────────────────────────┐
│ ▎DÉVELOPPEMENT            ⌄ │  │ ▎MÉDIA                    ⌄ │
│ ┌──┐┌──┐┌──┐┌──┐┌──┐        │  │ ┌──┐┌──┐┌──┐               │
│ └──┘└──┘└──┘└──┘└──┘        │  │ └──┘└──┘└──┘               │
└──────────────────────────────┘  └──────────────────────────────┘
```

## Fonctionnalités visées

| v0.1 (MVP) | Ensuite |
|---|---|
| Tiroirs : titre, position, taille | Import automatique avec heuristiques |
| Fond : couleur, opacité, bordure, rayon | Thèmes partageables (JSON) |
| Disposition : libre / grille / rangée | Recherche globale |
| Repli du tiroir (double-clic sur le titre) | Multi-écran |
| Glisser-déposer des raccourcis | Images de fond par tiroir |
| Sauvegarde `layout.json` | |

## Personnalisation

Chaque tiroir se règle par clic droit :

| Réglage | Options |
|---|---|
| Transparence | 40 / 55 / 70 / 85 / 100 % |
| Disposition | Grille · Rangée · Colonne |
| Alignement | Début · Centre · Fin |
| Couleur d'accent | 6 teintes |
| Largeur | 280 · 360 · 460 · 560 |
| Ouverture au clic | Simple · Double |
| Position | déplaçable, verrouillable |

Et le bouton **`+`** à gauche de chaque titre ouvre la liste cochable de tous les
raccourcis du bureau, avec recherche. C'est ce qui rend le glisser-déposer
optionnel : on peut masquer les icônes natives sans se retrouver coincé.

## Structure du dépôt

```
src/TiroirsBureau/     Application WPF
  Models/              layout.json, persistance, couleurs
  Services/            couche bureau, inventaire des raccourcis
  Views/               ZoneWindow (un tiroir = une fenêtre)
  Interop/             Win32, extraction d'icônes
spike/                 Prototype qui a validé la couche bureau
tools/                 Capture d'écran DPI-aware
```

## Configuration

Tout est dans `%APPDATA%\TiroirsBureau\layout.json`, éditable à la main :

```json
{
  "settings": { "activation": "double", "snapGrid": 8 },
  "zones": [{
    "title": "DÉVELOPPEMENT", "x": 56, "y": 120, "width": 360, "height": 250,
    "locked": false,
    "style": { "background": "#181822", "opacity": 0.9, "accent": "#89B4FA" },
    "layout": { "mode": "grid", "align": "start", "iconSize": 44 },
    "items": [{ "path": "C:\\Users\\...\\Desktop\\OpenCode.lnk" }]
  }]
}
```

## Développement

```powershell
winget install Microsoft.DotNet.SDK.8

cd src/TiroirsBureau
dotnet run
```

Le banc de mesure mémoire est dans le spike :

```powershell
cd spike
dotnet run -- --bench=full      # ou small, opaque, icons-b
```

## Licence

MIT — voir [LICENSE](LICENSE).
