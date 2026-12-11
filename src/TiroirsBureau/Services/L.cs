namespace TidyDesk.Services;

/// <summary>Langue courante de l'interface.</summary>
internal static class Loc
{
    public static string Language { get; private set; } = "fr";

    public static void Set(string? language) =>
        Language = language is "en" or "es" ? language : "fr";

    public static string Pick(string fr, string en, string es) => Language switch
    {
        "en" => en,
        "es" => es,
        _ => fr
    };
}

/// <summary>
/// Toutes les chaînes visibles. Une propriété = une phrase, dans les trois
/// langues. Ajouter une langue revient à ajouter une colonne dans Pick().
/// </summary>
internal static class L
{
    // ---------------------------------------------------------------- général

    public static string AppName => "TIDYDESK";
    public static string Cancel => Loc.Pick("Annuler", "Cancel", "Cancelar");
    public static string Validate => Loc.Pick("Valider", "OK", "Aceptar");
    public static string Delete => Loc.Pick("Supprimer", "Delete", "Eliminar");
    public static string Close => Loc.Pick("Fermer", "Close", "Cerrar");

    // ---------------------------------------------------------------- barre

    public static string BarNewDrawer => Loc.Pick("Tiroir", "Drawer", "Cajón");
    public static string BarSearch => Loc.Pick("Rechercher", "Search", "Buscar");
    public static string BarCustomize => Loc.Pick("Personnaliser", "Customize", "Personalizar");
    public static string BarArrange => Loc.Pick("Rangement", "Arrange", "Organizar");
    public static string BarPresets => Loc.Pick("Configurations", "Layouts", "Diseños");
    public static string BarWindowsIcons => Loc.Pick("Icônes Windows", "Windows icons", "Iconos de Windows");
    public static string BarToggle => Loc.Pick("Basculer", "Switch", "Cambiar");
    public static string BarAbout => Loc.Pick("À propos", "About", "Acerca de");

    public static string QuitTitle => Loc.Pick("Quitter TidyDesk", "Quit TidyDesk", "Salir de TidyDesk");
    public static string QuitMessage => Loc.Pick(
        "Fermer l'application ?\n\nLes icônes Windows seront rétablies.",
        "Close the application?\n\nWindows icons will be restored.",
        "¿Cerrar la aplicación?\n\nSe restaurarán los iconos de Windows.");

    public static string QuitAction => Loc.Pick("Quitter", "Quit", "Salir");

    // ---------------------------------------------------------------- rangement

    public static string ArrangeRows => Loc.Pick("Lignes", "Rows", "Filas");
    public static string ArrangeColumns => Loc.Pick("Colonnes", "Columns", "Columnas");
    public static string ArrangeTop => Loc.Pick("Centrer en haut", "Center top", "Centrar arriba");
    public static string ArrangeMiddle => Loc.Pick("Centrer au centre", "Center middle", "Centrar en el centro");
    public static string ArrangeBottom => Loc.Pick("Centrer en bas", "Center bottom", "Centrar abajo");

    // ---------------------------------------------------------------- configurations

    public static string PresetSave => Loc.Pick("Enregistrer la disposition…", "Save layout…", "Guardar diseño…");
    public static string PresetNone => Loc.Pick(
        "Aucune configuration enregistrée.",
        "No saved layout.",
        "Ningún diseño guardado.");

    public static string PresetSaveTitle => Loc.Pick(
        "Enregistrer la configuration", "Save layout", "Guardar diseño");

    public static string PresetSavePrompt => Loc.Pick(
        "Donne un nom à cette disposition pour la retrouver plus tard.",
        "Name this layout so you can find it later.",
        "Ponle un nombre a este diseño para encontrarlo después.");

    public static string PresetDeleteTitle => Loc.Pick(
        "Supprimer la configuration", "Delete layout", "Eliminar diseño");

    public static string PresetDeleteMessage(string name) => Loc.Pick(
        $"Supprimer « {name} » ?", $"Delete “{name}”?", $"¿Eliminar «{name}»?");

    public static string PresetLoadTitle(string name) => Loc.Pick(
        $"Charger « {name} »", $"Load “{name}”", $"Cargar «{name}»");

    public static string PresetLoadMessage => Loc.Pick(
        "La disposition actuelle va être remplacée.\nTu peux l'enregistrer d'abord.",
        "The current layout will be replaced.\nYou can save it first.",
        "El diseño actual será reemplazado.\nPuedes guardarlo primero.");

    public static string PresetReplace => Loc.Pick("Remplacer", "Replace", "Reemplazar");
    public static string PresetSaveThenLoad => Loc.Pick(
        "Enregistrer puis charger", "Save then load", "Guardar y cargar");

    // ---------------------------------------------------------------- options

    public static string OptionsTitle => Loc.Pick("PERSONNALISATION", "CUSTOMIZATION", "PERSONALIZACIÓN");
    public static string OptionsAllTitle => Loc.Pick("TOUS LES TIROIRS", "ALL DRAWERS", "TODOS LOS CAJONES");
    public static string OptName => Loc.Pick("Nom du tiroir", "Drawer name", "Nombre del cajón");
    public static string OptTransparency => Loc.Pick("Transparence", "Transparency", "Transparencia");
    public static string OptAccent => Loc.Pick("Couleur d'accent", "Accent color", "Color de acento");
    public static string OptBackground => Loc.Pick("Couleur du fond", "Background color", "Color de fondo");
    public static string OptLayout => Loc.Pick("Disposition", "Layout", "Disposición");
    public static string OptAlign => Loc.Pick("Alignement", "Alignment", "Alineación");
    public static string OptWidth => Loc.Pick("Largeur", "Width", "Ancho");
    public static string OptOpening => Loc.Pick("Ouverture", "Opening", "Apertura");
    public static string OptIconSize => Loc.Pick("Taille des icônes", "Icon size", "Tamaño de iconos");
    public static string OptBehavior => Loc.Pick("Comportement", "Behavior", "Comportamiento");
    public static string OptLanguage => Loc.Pick("Langue", "Language", "Idioma");
    public static string OptClock => Loc.Pick("Horloge", "Clock", "Reloj");
    public static string ClockShow => Loc.Pick("Afficher", "Show", "Mostrar");
    public static string ClockDate => Loc.Pick("Date", "Date", "Fecha");
    public static string ClockColor => Loc.Pick("Couleur", "Color", "Color");

    public static string GridMode => Loc.Pick("Grille", "Grid", "Cuadrícula");
    public static string RowMode => Loc.Pick("Rangée", "Row", "Fila");
    public static string ColumnMode => Loc.Pick("Colonne", "Column", "Columna");

    public static string AlignStart => Loc.Pick("Début", "Start", "Inicio");
    public static string AlignCenter => Loc.Pick("Centre", "Center", "Centro");
    public static string AlignEnd => Loc.Pick("Fin", "End", "Fin");

    public static string WidthNarrow => Loc.Pick("Étroit", "Narrow", "Estrecho");
    public static string WidthMedium => Loc.Pick("Moyen", "Medium", "Medio");
    public static string WidthWide => Loc.Pick("Large", "Wide", "Ancho");
    public static string WidthExtra => Loc.Pick("XL", "XL", "XL");

    public static string OpenSingle => Loc.Pick("Simple clic", "Single click", "Un clic");
    public static string OpenDouble => Loc.Pick("Double-clic", "Double click", "Doble clic");

    public static string Locked => Loc.Pick("Verrouillés", "Locked", "Bloqueados");
    public static string Shadow => Loc.Pick("Ombre", "Shadow", "Sombra");
    public static string Magnetic => Loc.Pick("Aimanté", "Magnetic", "Magnético");

    public static string BtnAddIcons => Loc.Pick("＋   Ajouter des icônes", "+   Add icons", "+   Añadir iconos");
    public static string BtnArrangeDrawers => Loc.Pick("Ranger les tiroirs", "Arrange drawers", "Ordenar cajones");
    public static string BtnArrangeAll => Loc.Pick("Tout ranger en lignes", "Arrange all in rows", "Ordenar todo en filas");
    public static string BtnDeleteDrawer => Loc.Pick("Supprimer ce tiroir", "Delete this drawer", "Eliminar este cajón");
    public static string BtnReset => Loc.Pick("Réinitialiser la disposition", "Reset layout", "Restablecer diseño");

    // ---------------------------------------------------------------- tiroir

    public static string TipAddIcons => Loc.Pick("Ajouter des icônes", "Add icons", "Añadir iconos");
    public static string TipCustomize => Loc.Pick("Personnaliser", "Customize", "Personalizar");
    public static string TipCollapse => Loc.Pick("Replier / déplier", "Collapse / expand", "Contraer / expandir");
    public static string TipRename => Loc.Pick("Double-clic pour renommer", "Double-click to rename", "Doble clic para renombrar");
    public static string TipIconSize => Loc.Pick("Taille des icônes", "Icon size", "Tamaño de iconos");

    // ---------------------------------------------------------------- sélecteur

    public static string PickerTitle => Loc.Pick("Ajouter au tiroir", "Add to drawer", "Añadir al cajón");
    public static string PickAll => Loc.Pick("Tout", "All", "Todo");
    public static string PickFolders => Loc.Pick("Dossiers", "Folders", "Carpetas");
    public static string PickApps => Loc.Pick("Applications", "Applications", "Aplicaciones");
    public static string PickInstalled => Loc.Pick("Apps installées", "Installed apps", "Apps instaladas");
    public static string PickFiles => Loc.Pick("Fichiers", "Files", "Archivos");
    public static string PickSelectAll => Loc.Pick("Tout sélectionner", "Select all", "Seleccionar todo");
    public static string PickEmpty => Loc.Pick("Aucun élément trouvé.", "Nothing found.", "No se encontró nada.");
    public static string PickRemove => Loc.Pick(
        "Retirer cette icône du tiroir", "Remove this icon from the drawer", "Quitar este icono del cajón");

    // ---------------------------------------------------------------- recherche

    public static string SearchNote => Loc.Pick(
        "Ordinateur inclus  ·  via Everything",
        "Computer included  ·  via Everything",
        "Equipo incluido  ·  vía Everything");

    public static string SearchEmpty => Loc.Pick("Aucun résultat.", "No results.", "Sin resultados.");
    public static string SearchComputer => Loc.Pick("ORDINATEUR", "COMPUTER", "EQUIPO");

    // ---------------------------------------------------------------- à propos

    public static string AboutTagline => Loc.Pick(
        "Range ton bureau comme un écran Android",
        "Tidy your desktop like an Android home screen",
        "Ordena tu escritorio como una pantalla de Android");

    public static string AboutAuthor => Loc.Pick("Auteur", "Author", "Autor");
    public static string AboutRole => Loc.Pick("Rôle", "Role", "Rol");
    public static string AboutRoleValue => Loc.Pick("Développeur", "Developer", "Desarrollador");
    public static string AboutLicense => Loc.Pick("Licence", "License", "Licencia");
    public static string AboutTech => Loc.Pick("Techno", "Stack", "Tecnología");

    public static string AboutNote => Loc.Pick(
        "Les fichiers ne quittent jamais le bureau : l'application n'est qu'une vue. La désinstaller remet tout comme avant.",
        "Files never leave your desktop: the app is only a view. Uninstalling it puts everything back.",
        "Los archivos nunca salen del escritorio: la aplicación es solo una vista. Desinstalarla lo devuelve todo.");

    public static string AboutRepo => Loc.Pick("Dépôt GitHub", "GitHub repository", "Repositorio GitHub");

    // ---------------------------------------------------------------- confirmations

    public static string DeleteDrawerTitle => Loc.Pick("Supprimer le tiroir", "Delete drawer", "Eliminar cajón");

    public static string DeleteDrawerMessage(string name, int count) => Loc.Pick(
        $"Supprimer {name} ?\n\n{count} élément(s) seront simplement oubliés — les fichiers restent sur le bureau.",
        $"Delete {name}?\n\n{count} item(s) will simply be forgotten — the files stay on your desktop.",
        $"¿Eliminar {name}?\n\n{count} elemento(s) se olvidarán sin más — los archivos siguen en el escritorio.");

    public static string ThisDrawer => Loc.Pick("ce tiroir", "this drawer", "este cajón");

    public static string ResetTitle => Loc.Pick("Réinitialiser", "Reset", "Restablecer");

    public static string ResetMessage => Loc.Pick(
        "Tous les tiroirs, positions et réglages seront remplacés par la disposition d'origine.\n\nLes fichiers du bureau ne sont pas touchés.",
        "All drawers, positions and settings will be replaced by the default layout.\n\nFiles on your desktop are not touched.",
        "Todos los cajones, posiciones y ajustes serán reemplazados por el diseño original.\n\nLos archivos del escritorio no se tocan.");

    public static string MissingTitle => Loc.Pick("Icône introuvable", "Icon not found", "Icono no encontrado");

    public static string MissingMessage(string label) => Loc.Pick(
        $"{label}\n\nLe fichier n'existe plus. Retirer la tuile ?",
        $"{label}\n\nThe file no longer exists. Remove the tile?",
        $"{label}\n\nEl archivo ya no existe. ¿Quitar la ficha?");

    // ---------------------------------------------------------------- langues

    public static string LangFr => "Français";
    public static string LangEn => "English";
    public static string LangEs => "Español";
}
