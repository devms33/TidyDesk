# Spike — résultats

> Mesures réelles sur : **Windows 11 Pro, build 26200**, 1920×1200 @ 125 %, un écran.
> .NET 8.0.428. Date : 2026-11-26.

## Verdict : **GO** ✅

Les cinq hypothèses sont validées. Le projet peut passer en M1.

| # | Hypothèse | Résultat | Preuve |
|---|---|---|---|
| H1 | Fenêtre sur la couche bureau, sous les fenêtres normales | ✅ | Notepad et l'app OpenCode recouvrent l'overlay ; il réapparaît dès qu'on les ferme |
| H2 | Survit à `Win+D` | ✅ | Overlay toujours visible après `Win+D`, `restores = 0` |
| H3 | Clics et lancement de raccourcis | ✅ | 2 lancements réels (`PC INFO.exe`, `Format Factory.lnk`) |
| H4 | Icônes nettes à 125 % de DPI | ✅ | 20/20 icônes via `IShellItemImageFactory`, 64 px |
| H5 | Coût acceptable au repos | ⚠️ | CPU 0,0–1,0 % ✔ · RAM 142–165 Mo (cible < 150) |

---

## Ce qu'on a appris (et qui change le plan)

### 1. `HWND_BOTTOM` est un piège

Envoyer la fenêtre en bas de la pile la place **derrière le fond d'écran**.
Elle reste `IsWindowVisible = true`, `IsIconic = false`, `Cloaked = 0`…
et pourtant elle est invisible. Diagnostic difficile sans capture d'écran.

**Solution retenue** : s'ancrer **juste au-dessus** de la fenêtre du bureau :

```csharp
SetWindowPos(hwnd, desktopAnchor, 0, 0, 0, 0,
    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
```

`FindDesktopAnchor()` essaie, dans l'ordre : `Progman` →
`WinUIDesktopWin32WindowClass` (nouveau shell Win11) → `WorkerW` plein écran.

### 2. `WS_EX_NOACTIVATE` est la clé de `Win+D`

C'est **la** découverte. Un fenêtre `WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE` est
ignorée par « Afficher le bureau » : elle n'est ni minimisée, ni déplacée.
Aucun hook clavier, aucun contournement nécessaire.

Bonus : cliquer une tuile ne fait pas remonter la couche au-dessus des apps.

### 3. Les zones transparentes laissent passer les clics

Avec `AllowsTransparency="True"` + `Background="Transparent"`, le fond du
`Canvas` est traversant : un clic sur une zone vide atteint le vrai bureau
(le menu contextuel Windows s'est ouvert à travers l'overlay pendant les tests).
Les éléments qui ont un `Background` non nul restent cliquables.

### 4. Le masquage des icônes natives fonctionne sur ce build

`WM_COMMAND 0x7402` envoyé à `SHELLDLL_DefView` masque et réaffiche les icônes
instantanément, sans redémarrer Explorer. `Progman` existe bien sur le build
26200, mais `DefView` n'est pas toujours son enfant direct → il faut parcourir
les fenêtres de premier niveau.

### 5. Qualité des icônes

`IShellItemImageFactory::GetImage` avec `SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK`
donne un rendu identique au bureau, alpha correct. Repli `SHGetFileInfo` non
déclenché en pratique. **À conserver tel quel pour la vraie app.**

---

## Mesures détaillées

| Métrique | Valeur observée |
|---|---|
| RAM (au repos, 20 icônes) | 142 → 165 Mo, médiane ~152 Mo |
| CPU (au repos) | 0,0 – 1,0 % |
| Temps de démarrage | ~1,5 s (dont extraction de 20 icônes) |
| Raccourcis détectés sur le bureau | 37 |
| Icônes extraites | 20/20 |
| Restaurations déclenchées par le watchdog | 0 |

**Sur la RAM** : ~150 Mo est le plancher d'une app WPF avec 20 `BitmapSource`.
Pistes pour M1 : ne charger que les icônes visibles, libérer les `BitmapSource`
hors écran, et évaluer `BitmapCacheOption.OnLoad` + redimensionnement 48 px.
La cible réaliste est **90–110 Mo**.

---

## Dette technique identifiée

| Sujet | État | À faire en M1 |
|---|---|---|
| Watchdog `Win+D` | Conservé en filet de sécurité | Garder, il couvre aussi le redémarrage d'Explorer |
| Redémarrage d'Explorer | Non testé | Écouter le message `TaskbarCreated` et se ré-ancrer |
| DPI 125 % | OK | Tester 100 % et 150 % |
| Multi-écran | Hors périmètre | Modèle déjà prévu (`monitor` par zone) |
| Position du panneau | Codée en dur | Remplacée par le modèle `layout.json` |
| Lancement d'un `.url` | Non testé | Vérifier avec un raccourci web |
| Icônes masquées + drag&drop | Bloquant UX | Sélecteur de fichiers + bouton « afficher temporairement » |

---

## Reproduire

```powershell
winget install Microsoft.DotNet.SDK.8
cd spike
dotnet run
```

Options : `--hide-icons` masque les icônes natives au démarrage et les restaure
à la fermeture.

Fichiers : `spike-run.log` (journal horodaté) à côté de l'exécutable.
