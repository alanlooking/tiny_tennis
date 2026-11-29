using UnityEngine;

/// <summary>
/// Подмена клипов в Animator'е под выбранного персонажа.
///
/// В базовом контроллере (PlayerAnimator.controller) лежат «пустые» клипы
/// с именами idle_north / walking_north / first_punch / second_punch_north.
/// AnimatorOverrideController заменяет их на клипы нужного скина.
///
/// south = false — игрок (лицом к сетке, клипы North)
/// south = true  — соперник (лицом к камере, клипы South)
/// </summary>
public static class SkinApplier
{
    private const string KeyIdle = "idle_north";
    private const string KeyWalk = "walking_north";
    private const string KeyHitPrimary = "first_punch";
    private const string KeyHitAlternate = "second_punch_north";

    /// <summary>Запоминает базовый контроллер, чтобы его можно было достать после подмены.</summary>
    public static RuntimeAnimatorController GetBaseController(Animator animator)
    {
        if (animator == null) return null;

        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        if (controller is AnimatorOverrideController overrideController)
            return overrideController.runtimeAnimatorController;

        return controller;
    }

    public static void Apply(Animator animator, RuntimeAnimatorController baseController, CharacterSkin skin, bool south)
    {
        if (animator == null || baseController == null || skin == null) return;

        AnimationClip idle = south ? skin.southIdleClip : skin.idleClip;
        AnimationClip walk = south ? skin.southWalkClip : skin.walkClip;
        AnimationClip hitPrimary = south ? skin.southHitPrimaryClip : skin.hitPrimaryClip;
        AnimationClip hitAlternate = south ? skin.southHitAlternateClip : skin.hitAlternateClip;

        var overrides = new AnimatorOverrideController(baseController);

        // Если полей юга нет — падаем обратно на северный набор, лишь бы не остаться голым.
        overrides[KeyIdle] = idle != null ? idle : skin.idleClip;
        overrides[KeyWalk] = walk != null ? walk : skin.walkClip;
        overrides[KeyHitPrimary] = hitPrimary != null ? hitPrimary : skin.hitPrimaryClip;
        overrides[KeyHitAlternate] = hitAlternate != null ? hitAlternate : skin.hitAlternateClip;

        animator.runtimeAnimatorController = overrides;
        animator.Rebind();
        animator.Update(0f);
    }
}
