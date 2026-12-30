using System;
using System.Globalization;

namespace SpeakerSwitch
{
    // Both translations live in the EXE, including messages used outside the tray.
    static class Ui
    {
        public static string Choice { get; private set; }
        public static bool Russian { get; private set; }
        public static CultureInfo Culture { get; private set; }

        static Ui() { Use("auto"); }

        public static void Use(string choice)
        {
            Choice = choice == "ru" || choice == "en" ? choice : "auto";
            Russian = Choice == "ru" || (Choice == "auto" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru");
            Culture = CultureInfo.GetCultureInfo(Russian ? "ru-RU" : "en-US");
        }

        public static string Title { get { return Russian ? "Акустика" : "SpeakerSwitch"; } }
        public static string Stereo { get { return Russian ? "Стерео" : "Stereo"; } }
        public static string Surround { get { return Russian ? "Объёмный звук" : "Surround sound"; } }
        public static string Intro { get { return Russian ? "Акустика в трее" : "SpeakerSwitch"; } }
        public static string IntroHint { get { return Russian ? "Клик по значку меняет режим" : "Click the tray icon to switch"; } }
        public static string Hint { get { return Russian ? "Клик — сменить режим" : "Click to switch"; } }
        public static string SelectOutput { get { return Russian ? "Выберите аудиовыход" : "Select an audio output"; } }
        public static string SelectHint { get { return Russian ? "Нажмите правой кнопкой на значок у часов и выберите аудиовыход." : "Right-click the tray icon and select an audio output."; } }
        public static string Unavailable { get { return Russian ? "Аудиовыход недоступен" : "Audio output unavailable"; } }
        public static string Output { get { return Russian ? "Аудиовыход" : "Audio output"; } }
        public static string FormatMenu { get { return Russian ? "Частота и разрядность" : "Sample rate and bit depth"; } }
        public static string Reopen { get { return Russian
            ? "Выход или формат уже изменился. Откройте меню заново."
            : "The output or format has changed. Reopen the tray menu."; } }
        public static string FormatHelp { get { return Russian
            ? "Укажите разрядность и частоту в герцах. Пример команды — SpeakerSwitch.exe /format 24 96000"
            : "Enter bit depth and sample rate in Hz. Try SpeakerSwitch.exe /format 24 96000"; } }
        public static string NoFormat(ushort depth, uint frequency)
        {
            return (Russian ? "Для текущего режима недоступен формат " : "The current layout does not support ") +
                Quality(depth, frequency) + ".";
        }
        public static string DefaultOutput { get { return Russian ? "По умолчанию в Windows" : "Windows default"; } }
        public static string ListFailed { get { return Russian ? "Не удалось получить список" : "Could not list audio outputs"; } }
        public static string Pause { get { return Russian ? "Переключать клавишей Pause" : "Switch with the Pause key"; } }
        public static string Startup { get { return Russian ? "Запускать вместе с Windows" : "Start with Windows"; } }
        public static string StartupDescription { get { return Russian
            ? "Запускать SpeakerSwitch в трее без уведомлений и смены режима звука"
            : "Start SpeakerSwitch silently in the tray without changing the speaker layout"; } }
        public static string StartupError { get { return Russian
            ? "Не удалось получить доступ к ярлыку SpeakerSwitch в папке автозагрузки Windows."
            : "Could not access the SpeakerSwitch shortcut in the Windows Startup folder."; } }
        public static string StartupConflict { get { return Russian
            ? "Ярлык SpeakerSwitch.lnk в папке автозагрузки уже используется для другой команды. Проверьте его в папке shell:startup."
            : "SpeakerSwitch.lnk is already used for a different command. Check the shortcut in shell:startup."; } }
        public static string Language { get { return Russian ? "Язык / Language" : "Language / Язык"; } }
        public static string Automatic { get { return Russian ? "Как в Windows" : "Use Windows language"; } }
        public static string SoundPanel { get { return Russian ? "Звук Windows…" : "Windows sound settings…"; } }
        public static string Exit { get { return Russian ? "Выход" : "Exit"; } }
        public static string PauseBusy { get { return Russian
            ? "Не удалось назначить Pause. Возможно, клавиша занята другой программой."
            : "Could not register the Pause key. Another app may be using it."; } }
        public static string NotExtended { get { return Russian
            ? "Устройство не использует расширенный формат звука Windows."
            : "This device does not use the Windows extensible audio format."; } }
        public static string UsePcm { get { return Russian
            ? "Выберите в Windows обычный PCM, стерео или 5.1. Проверьте, выключен ли пространственный звук."
            : "Select stereo or 5.1 PCM in Windows sound settings and turn off spatial sound."; } }
        public static string Disconnected { get { return Russian
            ? "Выбранный аудиовыход отключён. Подключите его или выберите другой в меню значка у часов."
            : "The selected output is disconnected. Reconnect it or choose another output from the tray menu."; } }
        public static string UnknownProperty { get { return Russian
            ? "Неизвестный тип настройки колонок." : "Unexpected speaker configuration property type."; } }
        public static string CheckFailed { get { return Russian
            ? "Не удалось проверить поддержку формата." : "Could not check audio format support."; } }
        public static string Unconfirmed { get { return Russian
            ? "Windows не подтвердила новый формат или конфигурацию колонок."
            : "Windows could not confirm the new audio format or speaker layout."; } }
        public static string Changed { get { return Russian
            ? "Формат изменился или включён пространственный звук. Проверьте настройки Windows."
            : "The audio format changed or spatial sound is enabled. Check Windows sound settings."; } }
        public static string Commands { get { return (Russian ? "Команды" : "Commands") +
            " — /toggle, /tray, /status, /stereo, /surround, /format 24 96000. " +
            (Russian ? "Для тихого запуска добавьте /quiet. Для автозагрузки используйте /tray /quiet." : "Add /quiet to suppress pop-ups. Use /tray /quiet at sign-in."); } }

        public static string Quality(ushort bits, uint rate)
        {
            return bits + (Russian ? " бит  ·  " : "-bit  ·  ") +
                (rate / 1000.0).ToString("0.###", Culture) + (Russian ? " кГц" : " kHz");
        }
        public static string Unsupported(Wave target)
        {
            return Russian
                ? "Выход не поддерживает " + target.Mode + " при " + target.Quality + ". Выберите другой формат в меню «Частота и разрядность» или смените аудиовыход."
                : "This output does not support " + target.Mode + " at " + target.Quality + ". Choose another format under Sample rate and bit depth or select another output.";
        }
        public static string RestoreFailed(string mode)
        {
            return Russian ? "Не удалось подтвердить восстановление режима " + mode + ". Проверьте звук в Windows."
                : "Could not verify that " + mode + " was restored. Check Windows sound settings.";
        }
        public static string Kept(string mode)
        {
            return Russian ? "Сохранён режим " + mode + "." : "The output is still set to " + mode + ".";
        }
        public static string AudioError(int code)
        {
            return (Russian ? "Проверьте подключение и закройте программы, занявшие аудиовыход. Код Windows 0x"
                : "Check the connection and close apps that may be using this output. Windows error 0x") + code.ToString("X8") + ".";
        }
    }
}
