using System;
using UnityEngine;

/// <summary>
/// Языковой слой меню. Хранит выбор в PlayerPrefs и раздаёт строки по ключу.
/// Все подписи в меню — компоненты LocalizedText, они сами перерисуются при смене языка.
/// </summary>
public class LanguageManager : MonoBehaviour
{
    public static LanguageManager Instance { get; private set; }

    public enum Language { Russian = 0, English = 1 }

    private const string PrefsKey = "Settings_Language";

    public event Action Changed;

    public Language Current { get; private set; } = Language.Russian;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        Current = (Language)Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, 0), 0, 1);
    }

    public void SetLanguage(int index)
    {
        var lang = (Language)Mathf.Clamp(index, 0, 1);
        if (lang == Current) return;

        Current = lang;
        PlayerPrefs.SetInt(PrefsKey, index);
        PlayerPrefs.Save();

        Changed?.Invoke();
    }

    /// <summary>Пиксельный шрифт рисует строчные как мелкие капители — выводим всё заглавными.</summary>
    public static string Upper(string text)
    {
        return string.IsNullOrEmpty(text) ? text : text.ToUpperInvariant();
    }

    public static string Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;

        bool ru = Instance == null || Instance.Current == Language.Russian;
        if (ru)
        {
            switch (key)
            {
                case "title": return "TINY TENNIS";
                case "start_game": return "Начать игру";
                case "settings": return "Настройки";
                case "exit": return "Выход";
                case "singleplayer": return "Одиночная игра";
                case "multiplayer": return "Мультиплеер";
                case "story": return "История";
                case "tournament": return "Турнир";
                case "versus": return "Противостояние";
                case "new_game": return "Новая игра";
                case "select_level": return "Выбор уровня";
                case "select_character": return "Выбрать персонажа";
                case "back": return "Назад";
                case "music": return "Музыка";
                case "sounds": return "Звуки";
                case "fullscreen": return "Полный экран";
                case "language": return "Язык";
                case "resolution": return "Разрешение";
                case "coming_soon": return "В разработке";
                case "choose_character": return "Выберите персонажа";
                case "choose_player_character": return "Выберите персонажа игрока";
                case "choose_computer_character": return "Выберите персонажа компьютера";
                case "confirm_selection": return "Подтвердить выбор";
                case "opponent": return "Соперник: ";
                case "intro_opponent": return "Соперник";
                case "intro_hint": return "Пробел / Enter — продолжить";
                case "serve_hint": return "Пробел — подача  ·  1 — удар  ·  2 — кручёный  ·  3 — суперудар  ·  Esc — меню";
                case "player_won": return "Вы победили!";
                case "bot_won": return "Вы проиграли";
                case "serve_player": return "Подача: вы";
                case "serve_bot": return "Подача: соперник";
                case "rally": return "Ударов в розыгрыше: ";
                case "press_any_key": return "Нажмите любую кнопку, чтобы продолжить";
                case "pause": return "Пауза";
                case "resume": return "Продолжить";
                case "restart": return "Заново";
                case "main_menu": return "Главное меню";
                case "controls_title": return "Управление";
                case "controls_text": return "Пробел — подача\n1 — прямой удар\n2 — кручёный удар\n3 — суперудар (когда полоска заряжена)\nEsc — пауза / назад";
                case "bind_move_left": return "Влево";
                case "bind_move_right": return "Вправо";
                case "bind_move_up": return "Вверх";
                case "bind_move_down": return "Вниз";
                case "bind_serve": return "Подача";
                case "bind_hit_primary": return "Прямой удар";
                case "bind_hit_alternate": return "Кручёный удар";
                case "bind_super": return "Суперудар";
                case "bind_section_move": return "Движение";
                case "bind_section_actions": return "Удары";
                case "bindings_primary": return "Основная";
                case "bindings_secondary": return "Дополнительная";
                case "bindings_instruction": return "Выберите клавишу, затем нажмите новую. Esc — отмена, Delete — очистить дополнительную.";
                case "bindings_listening": return "Нажмите новую клавишу";
                case "bindings_conflict": return "Клавиша уже назначена";
                case "bindings_primary_empty": return "Основная клавиша не может быть пустой";
                case "bindings_none": return "—";
                case "bindings_footer": return "Esc — пауза / назад (не меняется)\nИзменения сохраняются автоматически";
                case "bind_pause_back": return "Пауза / назад";
                case "bindings_reset": return "Сбросить";
                case "key_space": return "Пробел";
                case "difficulty": return "Сложность";
                case "difficulty_beginner": return "Начинающий";
                case "difficulty_easy": return "Лёгкий";
                case "difficulty_medium": return "Средний";
                case "difficulty_hard": return "Сложный";
                case "difficulty_extra": return "Очень сложный";
                case "set_player": return "Сет ваш!";
                case "set_bot": return "Сет соперника";
                case "point_player": return "Очко игроку";
                case "point_bot": return "Очко сопернику";
                case "match_player_won": return "Вы победили в матче!";
                case "match_bot_won": return "Вы проиграли матч";
                case "achievement_unlocked": return "Достижение получено";
                case "achievement_start_story": return "Начать режим истории";
                case "achievement_hits_100": return "Сделать 100 ударов по мячу";
                case "achievement_hits_1000": return "Сделать 1000 ударов по мячу";
                case "achievement_hits_10000": return "Сделать 10000 ударов по мячу";
                case "achievement_defeat_alan_final": return "Победить Алана в последнем матче";
                case "achievement_story_good_ending": return "Пройти режим истории с хорошей концовкой";
                case "achievement_story_bad_ending": return "Пройти режим истории с плохой концовкой";
                case "achievement_tournament_easy": return "Пройти турнир на легкой сложности";
                case "achievement_tournament_medium": return "Пройти турнир на средней сложности";
                case "achievement_tournament_hard": return "Пройти турнир на тяжелой сложности";
                case "achievement_tournament_extra_hard": return "Пройти турнир на очень тяжелой сложности";
                case "multiplayer_todo": return "Мультиплеер пока в разработке";
                case "story_todo": return "Сюжетный режим пока в разработке";
                default: return key;
            }
        }

        switch (key)
        {
            case "title": return "TINY TENNIS";
            case "start_game": return "Start Game";
            case "settings": return "Settings";
            case "exit": return "Exit";
            case "singleplayer": return "Singleplayer";
            case "multiplayer": return "Multiplayer";
            case "story": return "Story";
            case "tournament": return "Tournament";
            case "versus": return "Versus";
            case "new_game": return "New Game";
            case "select_level": return "Select Level";
            case "select_character": return "Select Character";
            case "back": return "Back";
            case "music": return "Music Volume";
            case "sounds": return "Sounds Volume";
            case "fullscreen": return "Fullscreen";
            case "language": return "Language";
            case "resolution": return "Resolution";
            case "coming_soon": return "Coming soon";
            case "choose_character": return "Choose your character";
            case "choose_player_character": return "Choose the player character";
            case "choose_computer_character": return "Choose the computer character";
            case "confirm_selection": return "Confirm selection";
            case "opponent": return "Opponent: ";
            case "intro_opponent": return "Opponent";
            case "intro_hint": return "Space / Enter — continue";
            case "serve_hint": return "Space — serve  ·  1 — hit  ·  2 — spin  ·  3 — super shot  ·  Esc — menu";
            case "player_won": return "You win!";
            case "bot_won": return "You lose";
            case "serve_player": return "Serve: you";
            case "serve_bot": return "Serve: opponent";
            case "rally": return "Hits in rally: ";
            case "press_any_key": return "Press any button to continue";
            case "pause": return "Paused";
            case "resume": return "Resume";
            case "restart": return "Restart";
            case "main_menu": return "Main Menu";
            case "controls_title": return "Controls";
            case "controls_text": return "Space — serve\n1 — straight hit\n2 — spin hit\n3 — super shot (when bar is full)\nEsc — pause / back";
            case "bind_move_left": return "Left";
            case "bind_move_right": return "Right";
            case "bind_move_up": return "Up";
            case "bind_move_down": return "Down";
            case "bind_serve": return "Serve";
            case "bind_hit_primary": return "Straight hit";
            case "bind_hit_alternate": return "Spin hit";
            case "bind_super": return "Super shot";
            case "bind_section_move": return "Movement";
            case "bind_section_actions": return "Shots";
            case "bindings_primary": return "Primary";
            case "bindings_secondary": return "Alternate";
            case "bindings_instruction": return "Select a key, then press a new one. Esc — cancel, Delete — clear the alternate.";
            case "bindings_listening": return "Press a new key";
            case "bindings_conflict": return "Key already assigned";
            case "bindings_primary_empty": return "Primary key cannot be empty";
            case "bindings_none": return "—";
            case "bindings_footer": return "Esc — pause / back (fixed)\nChanges are saved automatically";
            case "bind_pause_back": return "Pause / back";
            case "bindings_reset": return "Reset";
            case "key_space": return "Space";
            case "difficulty": return "Difficulty";
            case "difficulty_beginner": return "Beginner";
            case "difficulty_easy": return "Easy";
            case "difficulty_medium": return "Medium";
            case "difficulty_hard": return "Hard";
            case "difficulty_extra": return "Extra Hard";
            case "set_player": return "Set won!";
            case "set_bot": return "Opponent's set";
            case "point_player": return "Point to player";
            case "point_bot": return "Point to opponent";
            case "match_player_won": return "You won the match!";
            case "match_bot_won": return "You lost the match";
            case "achievement_unlocked": return "Achievement unlocked";
            case "achievement_start_story": return "Start Story Mode";
            case "achievement_hits_100": return "Hit the ball 100 times";
            case "achievement_hits_1000": return "Hit the ball 1,000 times";
            case "achievement_hits_10000": return "Hit the ball 10,000 times";
            case "achievement_defeat_alan_final": return "Defeat Alan in the final match";
            case "achievement_story_good_ending": return "Complete Story Mode with the good ending";
            case "achievement_story_bad_ending": return "Complete Story Mode with the bad ending";
            case "achievement_tournament_easy": return "Win the tournament on Easy difficulty";
            case "achievement_tournament_medium": return "Win the tournament on Medium difficulty";
            case "achievement_tournament_hard": return "Win the tournament on Hard difficulty";
            case "achievement_tournament_extra_hard": return "Win the tournament on Very Hard difficulty";
            case "multiplayer_todo": return "Multiplayer is not ready yet";
            case "story_todo": return "Story mode is not ready yet";
            default: return key;
        }
    }
}
