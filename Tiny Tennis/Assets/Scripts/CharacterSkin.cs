using UnityEngine;

// Голос персонажа при ударе по мячу.
public enum VoiceGender
{
    Male = 0,
    Female = 1
}

// Описание персонажа: портрет для экрана выбора + клипы всех анимаций.
// Клипы разделены на два набора:
//   North — персонаж лицом «в глубину» (наш игрок, он бьёт по мячу от камеры)
//   South — персонаж лицом к камере (соперник по ту сторону стола)
[CreateAssetMenu(fileName = "NewCharacterSkin", menuName = "PingPong/Character Skin")]
public class CharacterSkin : ScriptableObject
{
    [Header("Инфо")]
    public string displayName = "Персонаж";
    [Tooltip("Имя для русской раскладки (из names.txt)")]
    public string displayNameRu;
    [Tooltip("Имя для английской раскладки (из names.txt)")]
    public string displayNameEn;
    public Sprite portrait; // Портрет для кнопки выбора

    [Header("Голос")]
    [Tooltip("Голос при суперударе: женским персонажам — женский, мужским — мужской")]
    public VoiceGender voiceGender = VoiceGender.Male;

    [Header("Клипы — North (игрок)")]
    public AnimationClip idleClip;
    public AnimationClip walkClip;          // не забыть Loop Time!
    public AnimationClip hitPrimaryClip;
    public AnimationClip hitAlternateClip;

    [Header("Клипы — South (соперник)")]
    public AnimationClip southIdleClip;
    public AnimationClip southWalkClip;
    public AnimationClip southHitPrimaryClip;
    public AnimationClip southHitAlternateClip;

    /// <summary>Имя персонажа для текущего языка.</summary>
    public string GetDisplayName(bool russian)
    {
        string name = russian ? displayNameRu : displayNameEn;
        if (!string.IsNullOrEmpty(name)) return name;
        return displayName;
    }

    /// <summary>Все клипы на месте? (true, если заполнены оба набора)</summary>
    public bool IsComplete
    {
        get
        {
            return idleClip != null && walkClip != null && hitPrimaryClip != null && hitAlternateClip != null &&
                   southIdleClip != null && southWalkClip != null &&
                   southHitPrimaryClip != null && southHitAlternateClip != null;
        }
    }
}
