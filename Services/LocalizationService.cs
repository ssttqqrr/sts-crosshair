using System;
using System.Collections.Generic;

namespace StsCrosshair.Services
{
    public enum AppLanguage { En, Ru, De }

    /// <summary>UI strings for English / Russian / German, switched live without restart.</summary>
    public class LocalizationService
    {
        public AppLanguage Current { get; private set; }
        public event Action LanguageChanged;

        public string Code
        {
            get
            {
                switch (Current)
                {
                    case AppLanguage.Ru: return "ru";
                    case AppLanguage.De: return "de";
                    default: return "en";
                }
            }
        }

        public LocalizationService(string code)
        {
            Current = Parse(code);
        }

        public static AppLanguage Parse(string code)
        {
            if (string.Equals(code, "ru", StringComparison.OrdinalIgnoreCase)) return AppLanguage.Ru;
            if (string.Equals(code, "de", StringComparison.OrdinalIgnoreCase)) return AppLanguage.De;
            return AppLanguage.En;
        }

        public void SetLanguage(AppLanguage language)
        {
            if (Current == language) return;
            Current = language;
            if (LanguageChanged != null) LanguageChanged.Invoke();
        }

        public bool Has(string key)
        {
            return Strings[AppLanguage.En].ContainsKey(key);
        }

        public string Get(string key)
        {
            Dictionary<string, string> table;
            string value;
            if (Strings.TryGetValue(Current, out table) && table.TryGetValue(key, out value))
                return value;
            if (Strings[AppLanguage.En].TryGetValue(key, out value))
                return value;
            return key;
        }

        private static Dictionary<string, string> T(string en, string ru, string de)
        {
            return new Dictionary<string, string>
            {
                { "en", en }, { "ru", ru }, { "de", de }
            };
        }

        private static readonly Dictionary<AppLanguage, Dictionary<string, string>> Strings = Build();

        private static Dictionary<AppLanguage, Dictionary<string, string>> Build()
        {
            var raw = new Dictionary<string, Dictionary<string, string>>
            {
                { "center",              T("Center", "Центр", "Mitte") },
                { "show_overlay",        T("Show overlay", "Показать оверлей", "Overlay anzeigen") },
                { "hide_overlay",        T("Hide overlay", "Скрыть оверлей", "Overlay ausblenden") },
                { "hotkey",              T("Hotkey: Alt+F8", "Горячая клавиша: Alt+F8", "Hotkey: Alt+F8") },
                { "sec_crosshair",       T("Crosshair settings", "Настройки прицела", "Fadenkreuz-Einstellungen") },
                { "sec_color",           T("Color", "Цвет", "Farbe") },
                { "sec_position",        T("Position", "Положение", "Position") },
                { "sec_presets",         T("Presets", "Пресеты", "Voreinstellungen") },
                { "sec_overlay",         T("Overlay settings", "Настройки оверлея", "Overlay-Einstellungen") },
                { "show_dot",            T("Center dot", "Центральная точка", "Mittelpunkt") },
                { "show_lines",          T("Four lines", "Четыре линии", "Vier Linien") },
                { "show_circle",         T("Circle", "Круг", "Kreis") },
                { "show_x",              T("X lines", "Линии X", "X-Linien") },
                { "show_outline",        T("Outline", "Обводка", "Umriss") },
                { "dot_size",            T("Dot size", "Размер точки", "Punktgröße") },
                { "line_length",         T("Line length", "Длина линии", "Linienlänge") },
                { "gap",                 T("Gap", "Зазор", "Abstand") },
                { "thickness",           T("Thickness", "Толщина", "Dicke") },
                { "circle_radius",       T("Circle radius", "Радиус круга", "Kreisradius") },
                { "circle_thickness",    T("Circle thickness", "Толщина круга", "Kreisdicke") },
                { "opacity",             T("Opacity", "Непрозрачность", "Deckkraft") },
                { "outline_thickness",   T("Outline thickness", "Толщина обводки", "Umrissdicke") },
                { "custom_color",        T("Custom…", "Свой…", "Benutzerdefiniert…") },
                { "monitor",             T("Monitor", "Монитор", "Monitor") },
                { "center_on_screen",    T("Center on screen", "В центр экрана", "Auf Bildschirmmitte") },
                { "pos_x",               T("X", "X", "X") },
                { "pos_y",               T("Y", "Y", "Y") },
                { "lock_position",       T("Lock position (click-through)", "Зафиксировать положение (ввод проходит сквозь)", "Position sperren (Durchklick)") },
                { "start_with_windows",  T("Start with Windows", "Запуск с Windows", "Mit Windows starten") },
                { "drag_hint",           T("Tip: uncheck \"Lock position\" to drag the crosshair anywhere on screen.", "Подсказка: сними фиксацию положения, чтобы перетаскивать прицел по экрану.", "Tipp: Sperre aufheben, um das Fadenkreuz frei auf dem Bildschirm zu ziehen.") },
                { "tray_hint",           T("Closing the window minimizes STS Crosshair to the tray. Right-click the tray icon to exit.", "Закрытие окна сворачивает STS Crosshair в трей. Выйти можно через значок в трее.", "Beim Schließen wird STS Crosshair im Tray minimiert. Zum Beenden auf das Tray-Symbol rechtsklicken.") },
                { "save",                T("Save", "Сохранить", "Speichern") },
                { "my_crosshairs",       T("My crosshairs", "Мои прицелы", "Meine Fadenkreuze") },
                { "favourites_only",     T("Favourites only", "Только избранное", "Nur Favoriten") },
                { "exit",                T("Exit", "Выход", "Beenden") },
                { "overlay_active",      T("Overlay active", "Оверлей активен", "Overlay aktiv") },
                { "overlay_hidden",      T("Overlay hidden", "Оверлей скрыт", "Overlay ausgeblendet") },
                { "show_window",         T("Show STS Crosshair", "Показать STS Crosshair", "STS Crosshair anzeigen") },
                { "no_presets",          T("No favourites yet — star a preset to pin it here.", "Избранного пока нет — отметьте пресет звездой.", "Noch keine Favoriten — markieren Sie eine Voreinstellung mit einem Stern.") },
                { "apply_preset",        T("Apply", "Применить", "Anwenden") },
                { "fav_add",             T("Add to favourites", "В избранное", "Zu Favoriten hinzufügen") },
                { "fav_remove",          T("Remove from favourites", "Убрать из избранного", "Von Favoriten entfernen") },
                { "rename",              T("Rename", "Переименовать", "Umbenennen") },
                { "duplicate",           T("Duplicate", "Дублировать", "Duplizieren") },
                { "delete",              T("Delete", "Удалить", "Löschen") },
                { "save_title",          T("Save crosshair", "Сохранить прицел", "Fadenkreuz speichern") },
                { "rename_title",        T("Rename crosshair", "Переименовать прицел", "Fadenkreuz umbenennen") },
                { "name_label",          T("Name:", "Название:", "Name:") },
                { "cancel",              T("Cancel", "Отмена", "Abbrechen") },
                { "delete_confirm",      T("Delete preset \"{0}\"?", "Удалить пресет \"{0}\"?", "Voreinstellung \"{0}\" löschen?") },
                { "color_title",         T("Custom color", "Свой цвет", "Benutzerdefinierte Farbe") },
                { "red",                 T("Red", "Красный", "Rot") },
                { "green",               T("Green", "Зелёный", "Grün") },
                { "blue",                T("Blue", "Синий", "Blau") },
                { "hex",                 T("Hex:", "Hex:", "Hex:") },
                { "display_name",        T("Display {0}", "Дисплей {0}", "Anzeige {0}") },
                { "primary_label",       T("primary", "основной", "primär") },
                { "copy_suffix",         T("copy", "копия", "Kopie") },
                { "my_crosshair_n",      T("My Crosshair {0}", "Мой прицел {0}", "Mein Fadenkreuz {0}") },
                { "saved_status",        T("Saved: {0}", "Сохранено: {0}", "Gespeichert: {0}") },
                { "modified_status",     T("Modified (unsaved changes)", "Изменён (не сохранено)", "Geändert (nicht gespeichert)") },
                { "applied_status",      T("Applied: {0}", "Применено: {0}", "Angewendet: {0}") },
                { "share_code",          T("Share code", "Поделиться кодом", "Code teilen") },
                { "import_code",         T("Import code", "Импорт кода", "Code importieren") },
                { "share_title",         T("Share crosshair", "Поделиться прицелом", "Fadenkreuz teilen") },
                { "share_hint",          T("Send this code to a friend. They paste it via Import code to get this exact crosshair.", "Отправьте этот код другу. Он вставит его через «Импорт кода» и получит точно такой же прицел.", "Senden Sie diesen Code an einen Freund. Er fügt ihn über „Code importieren“ ein und erhält genau dieses Fadenkreuz.") },
                { "import_title",        T("Import crosshair", "Импорт прицела", "Fadenkreuz importieren") },
                { "import_hint",         T("Paste a STS Crosshair code:", "Вставьте код STS Crosshair:", "STS Crosshair-Code einfügen:") },
                { "copy",                T("Copy", "Копировать", "Kopieren") },
                { "copied",              T("Copied!", "Скопировано!", "Kopiert!") },
                { "close",               T("Close", "Закрыть", "Schließen") },
                { "invalid_code",        T("This doesn't look like a valid STS Crosshair code.", "Похоже, это не код STS Crosshair.", "Das scheint kein gültiger STS Crosshair-Code zu sein.") },
                { "image_crosshair",     T("Image crosshair", "Прицел-картинка", "Bild-Fadenkreuz") },
                { "tint_image",          T("Tint image", "Тонировать картинку", "Bild einfärben") },
                { "choose_image",        T("Choose image…", "Выбрать картинку…", "Bild wählen…") },
                { "image_size",          T("Image size", "Размер картинки", "Bildgröße") },
                { "no_image",            T("No image selected", "Картинка не выбрана", "Kein Bild ausgewählt") },
                { "per_side",            T("Per-side lines", "Линии по сторонам", "Seitenlinien getrennt") },
                { "side",                T("Side", "Сторона", "Seite") },
                { "side_top",            T("Top", "Сверху", "Oben") },
                { "side_bottom",         T("Bottom", "Снизу", "Unten") },
                { "side_left",           T("Left", "Слева", "Links") },
                { "side_right",          T("Right", "Справа", "Rechts") },
                { "bind_hotkey",         T("Bind", "Задать", "Belegen") },
                { "press_keys",          T("Press keys…", "Нажмите клавиши…", "Tasten drücken…") },
                { "hotkey_label",        T("Hotkey", "Горячая клавиша", "Hotkey") },
                { "hotkey_set",          T("Hotkey set: {0}", "Горячая клавиша: {0}", "Hotkey eingestellt: {0}") },
                { "hotkey_unavailable",  T("That hotkey is already in use by another app.", "Эта горячая клавиша уже занята другой программой.", "Dieser Hotkey wird bereits von einer anderen App verwendet.") },
                { "fav_hotkeys_hint",    T("Preset hotkeys: Alt+1 to Alt+5 apply your first favourites.", "Горячие клавиши пресетов: Alt+1…Alt+5 применяют первое избранное.", "Voreinstellungs-Hotkeys: Alt+1 bis Alt+5 wenden Ihre ersten Favoriten an.") },
                { "animations",          T("Animated background", "Анимированный фон", "Animierter Hintergrund") },
                { "check_updates",       T("Check for updates", "Проверять обновления", "Nach Updates suchen") },
                { "update_available",    T("A new version is available: {0}", "Доступна новая версия: {0}", "Eine neue Version ist verfügbar: {0}") },
                { "update_title",        T("Update available", "Доступно обновление", "Update verfügbar") },
                { "check_now",           T("Check now", "Проверить сейчас", "Jetzt prüfen") },
                { "update_checking",     T("Checking for updates…", "Проверка обновлений…", "Suche nach Updates…") },
                { "update_none",         T("You're up to date ({0})", "У вас последняя версия ({0})", "Sie sind auf dem neuesten Stand ({0})") },
                { "update_downloading",  T("Downloading update {0}…", "Скачивание обновления {0}…", "Update {0} wird heruntergeladen…") },
                { "update_installing",   T("Installing update — STS will restart…", "Установка обновления — STS перезапустится…", "Update wird installiert — STS wird neu gestartet…") },
                { "update_failed",       T("Update check failed. Try again later.", "Не удалось проверить обновления. Попробуйте позже.", "Updateprüfung fehlgeschlagen. Versuchen Sie es später erneut.") },
                { "game_profiles",       T("Game profiles", "Профили игр", "Spielprofile") },
                { "auto_profiles",       T("Auto-switch by game", "Автопереключение по игре", "Automatisch pro Spiel wechseln") },
                { "add_current_game",    T("Add current game", "Добавить текущую игру", "Aktuelles Spiel hinzufügen") },
                { "last_game",           T("Last focused game:", "Последняя игра:", "Zuletzt fokussiert:") },
                { "no_game_focused",     T("Focus a game first, then click Add current game.", "Сначала сфокусируйте игру, затем нажмите «Добавить текущую игру».", "Fokussieren Sie zuerst ein Spiel und klicken Sie dann auf „Aktuelles Spiel hinzufügen“.") },
                { "no_profiles",         T("No game profiles yet. Focus a game, then click Add current game.", "Профилей игр пока нет. Сфокусируйте игру и нажмите «Добавить текущую игру».", "Noch keine Spielprofile. Fokussieren Sie ein Spiel und klicken Sie auf „Aktuelles Spiel hinzufügen“.") },
                { "scene_dark",          T("Dark scene", "Тёмная сцена", "Dunkle Szene") },
                { "scene_bright",        T("Bright scene", "Светлая сцена", "Helle Szene") },
                { "scene_aim_range",     T("Aim Range", "Тир", "Zielbereich") },
                { "scene_city",          T("City", "Город", "Stadt") },
                { "scene_forest",        T("Forest", "Лес", "Wald") },
                { "scene_arena",         T("Arena", "Арена", "Arena") },
                { "scene_dayz",          T("DayZ", "DayZ", "DayZ") },
                { "scene_blank_black",   T("Blank Black", "Чёрный экран", "Blank Schwarz") },
                { "scene_blank_white",   T("Blank White", "Белый экран", "Blank Weiß") },
                { "scene_3d",            T("3D Range", "3D тир", "3D-Stand") },
                { "tab_builder",         T("Builder", "Конструктор", "Builder") },
                { "tab_settings",        T("Settings", "Настройки", "Einstellungen") },
                { "overlay_opacity",     T("Overlay opacity", "Прозрачность оверлея", "Overlay-Deckkraft") },
                { "start_minimized",     T("Start minimized", "Запуск в трей", "Minimiert starten") },
                { "center_x",            T("Center X", "Центр по X", "X zentrieren") },
                { "center_y",            T("Center Y", "Центр по Y", "Y zentrieren") },
                { "nudge_label",         T("Nudge", "Сдвиг", "Verschieben") },
                { "nudge_hint",          T("Shift = 10 px", "Shift = 10 px", "Shift = 10 px") },
                { "draw_label",          T("Draw your own", "Нарисуй свой", "Selber zeichnen") },
                { "draw_mode",           T("Draw mode", "Режим рисования", "Zeichenmodus") },
                { "draw_thickness",      T("Brush size", "Размер кисти", "Pinselstärke") },
                { "draw_size",           T("Draw size", "Размер рисунка", "Zeichengröße") },
                { "undo_stroke",         T("Undo stroke", "Отменить штрих", "Strich zurück") },
                { "clear_draw",          T("Clear drawing", "Очистить рисунок", "Zeichnung löschen") },
                { "draw_hint",           T("Draw with your mouse — it uses your crosshair color.", "Рисуйте мышью — используется цвет вашего прицела.", "Zeichnen Sie mit der Maus — es wird Ihre Fadenkreuzfarbe verwendet.") },
                { "preview_label",       T("Preview", "Предпросмотр", "Vorschau") },
                { "elements_label",      T("Crosshair parts", "Элементы прицела", "Fadenkreuz-Teile") },
                { "group_lines",         T("Lines", "Линии", "Linien") },
                { "group_dot_circle",    T("Dot & circle", "Точка и круг", "Punkt & Kreis") },
                { "group_appearance",    T("Appearance", "Внешний вид", "Aussehen") },
                { "advanced_label",      T("Advanced", "Дополнительно", "Erweitert") },
                { "line_ends",           T("Line ends", "Концы линий", "Linienenden") },
                { "ends_square",         T("Square", "Квадратные", "Quadratisch") },
                { "ends_round",          T("Round", "Круглые", "Abgerundet") },
                { "dot_shape",           T("Dot shape", "Форма точки", "Punktform") },
                { "shape_round",         T("Round", "Круглая", "Rund") },
                { "shape_square",        T("Square", "Квадратная", "Quadratisch") },
                { "outline_color",       T("Outline color", "Цвет обводки", "Umrissfarbe") },
                { "outline_auto",        T("Auto", "Авто", "Automatisch") },
                { "outline_black",       T("Black", "Чёрный", "Schwarz") },
                { "outline_white",       T("White", "Белый", "Weiß") },
                { "preview_guides",      T("Preview guides", "Сетка предпросмотра", "Vorschau-Hilfslinien") },
                { "randomize",           T("Randomize", "Случайно", "Zufällig") },
                { "reset_defaults",      T("Reset", "Сброс", "Zurücksetzen") },
                { "search_presets",      T("Search presets…", "Поиск пресетов…", "Voreinstellungen suchen…") },
                { "no_search_results",   T("No presets match your search.", "По запросу ничего не найдено.", "Keine Voreinstellungen für Ihre Suche.") },
                { "help_hint",           T("Tip: use borderless fullscreen in games. Run STS as administrator for elevated games.", "Подсказка: используйте полноэкранный оконный режим в играх. Для игр от админа запускайте STS от админа.", "Tipp: Verwenden Sie randlosen Vollbildmodus in Spielen. Starten Sie STS als Administrator für erhöhte Spiele.") },

                { "builtin_minimal_dot",   T("Minimal Dot", "Минимум", "Minimaler Punkt") },
                { "builtin_classic_cross", T("Classic Cross", "Классика", "Klassisches Kreuz") },
                { "builtin_cs_style",      T("CS Style", "CS стиль", "CS-Stil") },
                { "builtin_valorant_style",T("Valorant Style", "Valorant стиль", "Valorant-Stil") },
                { "builtin_circle_dot",    T("Circle Dot", "Круг с точкой", "Kreis mit Punkt") },
                { "builtin_small_x",       T("Small X", "Малый X", "Kleines X") },
                { "builtin_bold_outline",  T("Bold Outline", "Жирная обводка", "Starker Umriss") },
                { "builtin_green_dot",     T("Green Dot", "Зелёная точка", "Grüner Punkt") },
                { "builtin_red_dot",       T("Red Dot", "Красная точка", "Roter Punkt") },
                { "builtin_tiny_cross",    T("Tiny Cross", "Малый крест", "Kleines Kreuz") },
                { "builtin_long_cross",    T("Long Cross", "Длинный крест", "Langes Kreuz") },
                { "builtin_thick_cross",   T("Thick Cross", "Толстый крест", "Dickes Kreuz") },
                { "builtin_hollow_circle", T("Hollow Circle", "Пустой круг", "Hohler Kreis") },
                { "builtin_circle_cross",  T("Circle Cross", "Круг с крестом", "Kreis mit Kreuz") },
                { "builtin_target",        T("Target", "Мишень", "Ziel") },
                { "builtin_sniper",        T("Sniper", "Снайпер", "Scharfschütze") },
                { "builtin_pink_cross",    T("Pink Cross", "Розовый крест", "Rosa Kreuz") },
                { "builtin_purple_x",      T("Purple X", "Фиолетовый X", "Violettes X") },
                { "builtin_orange_cross",  T("Orange Cross", "Оранжевый крест", "Orange Kreuz") },
                { "builtin_stealth_black", T("Stealth Black", "Чёрный прицел", "Schwarzes Fadenkreuz") },
                { "builtin_cs2_default",   T("CS2 Default", "CS2 по умолчанию", "CS2 Standard") },
                { "builtin_cs2_dot",       T("CS2 Dot", "CS2 точка", "CS2 Punkt") },
                { "builtin_cs2_micro",     T("CS2 Micro", "CS2 микро", "CS2 Mikro") },
                { "builtin_cs2_compact",   T("CS2 Compact", "CS2 компакт", "CS2 Kompakt") },
                { "builtin_cs2_classic",   T("CS2 Classic", "CS2 классика", "CS2 Klassik") },
                { "builtin_micro_dot",     T("Micro Dot", "Микро-точка", "Mikro-Punkt") },
                { "builtin_tiny_dot",      T("Tiny Dot", "Крошечная точка", "Winziger Punkt") },
                { "builtin_pinpoint",      T("Pinpoint", "Точный центр", "Zielgenau") },
                { "builtin_mini_cross",    T("Mini Cross", "Мини-крест", "Mini-Kreuz") },
                { "builtin_dot_plus",      T("Dot Plus", "Точка плюс", "Punkt Plus") },
                { "builtin_cs2_yellow",    T("CS2 Yellow", "CS2 жёлтый", "CS2 Gelb") },
                { "builtin_cs2_red_dot",   T("CS2 Red Dot", "CS2 красная точка", "CS2 Roter Punkt") },
            };

            var result = new Dictionary<AppLanguage, Dictionary<string, string>>
            {
                { AppLanguage.En, new Dictionary<string, string>() },
                { AppLanguage.Ru, new Dictionary<string, string>() },
                { AppLanguage.De, new Dictionary<string, string>() }
            };

            foreach (var pair in raw)
            {
                result[AppLanguage.En][pair.Key] = pair.Value["en"];
                result[AppLanguage.Ru][pair.Key] = pair.Value["ru"];
                result[AppLanguage.De][pair.Key] = pair.Value["de"];
            }
            return result;
        }
    }
}
