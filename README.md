# TiroirsBureau

Ranger le bureau Windows comme on range un écran Android : des **tiroirs** (zones)
avec un titre, une couleur, un fond, dans lesquels on glisse ses raccourcis.

> **État : spike technique validé (GO).** Le prototype Win32 fonctionne sur
> Windows 11 build 26200 — voir [`spike/RESULTS.md`](spike/RESULTS.md).
> L'application réelle n'est pas encore commencée.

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

## Structure du dépôt

```
spike/     Prototype jetable qui valide les hypothèses Win32 (Go/No-Go)
tools/     Outils de dev (capture d'écran)
```

L'application finale vivra dans `src/` une fois le spike validé.

## Pile technique

- C# / .NET 8 / WPF
- `win-x64`, publié en exécutable autonome
- Licence MIT

## Développement

```powershell
winget install Microsoft.DotNet.SDK.8

cd spike
dotnet build
dotnet run
```

## Licence

MIT — voir [LICENSE](LICENSE).
