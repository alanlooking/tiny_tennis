// TextureImporter.spritesheet помечен как устаревший, но в Unity 6 по-прежнему
// применяет нарезку. Новый API (ISpriteEditorDataProvider) требует отдельной
// зависимости com.unity.2d.sprite — пока не тащим её ради одной функции.
#pragma warning disable 0618

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Генератор ассетов персонажей для Tiny Tennis.
///
/// Делает за один проход:
///   1. Настройки импорта ВСЕХ изображений: 32 PPU, сжатие None, фильтр Point.
///   2. Нарезку листов персонажей ровной сеткой 32x32 (вместо авто-нарезки).
///   3. AnimationClip'ы на персонажа: Idle / Walk / HitPrimary / HitAlternate.
///   4. Базовые клипы (idle_north, walking_north, first_punch, second_punch_north)
///      и AnimatorController'ы Player/Bot, на которые опирается CharacterSelectScreen.
///   5. Заполнение CharacterSkin: свой портрет + свои клипы.
///
/// Запуск из редактора: Tools -> Tiny Tennis -> Build Character Assets
/// Запуск из консоли:   Unity.exe -batchmode -quit -projectPath <project> -executeMethod CharacterAssetBuilder.BuildAll
/// </summary>
public static class CharacterAssetBuilder
{
    private const string CharsRoot = "Assets/Sprites/characters";
    private const string SkinsRoot = "Assets/Sprites/skins";
    private const string PortraitsRoot = "Assets/Sprites/portraits";
    private const string AnimsRoot = "Assets/Animations";
    private const string BaseAnimsRoot = AnimsRoot + "/Base";

    private const int CellSize = 32;
    private const int PixelsPerUnit = 32;
    private const float WalkFps = 8f;
    private const float HitFps = 16f;
    private const float IdleFps = 8f;

    private static readonly string[] PlatformNames =
    {
        "Standalone", "Android", "WebGL", "WindowsStoreApps", "iPhone", "tvOS"
    };

    /// <summary>Скины с женским голосом при суперударе (нормализованные ключи папок).</summary>
    private static readonly HashSet<string> FemaleVoiceKeys = new HashSet<string>
    {
        "alice", "alternativealice", "alternativepinkgirl", "brunettegirl", "catgirl",
        "elizabet", "emma", "evelina", "pinkgirl", "witchgirl"
    };

    private class CharSet
    {
        public string Key;          // нормализованное имя (afroguy)
        public string Folder;       // Assets/Sprites/characters/afroguy
        public string FolderName;   // afroguy
        public string Pretty;       // Afro Guy
        public string IdleSheet;
        public string WalkSheet;
        public string HitPrimarySheet;
        public string HitAlternateSheet;
        public string SouthIdleSheet;
        public string SouthWalkSheet;
        public string SouthHitPrimarySheet;
        public string SouthHitAlternateSheet;
        public Dictionary<string, AnimationClip> Clips = new Dictionary<string, AnimationClip>();
    }

    [MenuItem("Tools/Tiny Tennis/Build Character Assets")]
    public static void BuildAllFromMenu()
    {
        BuildAll();
    }

    [MenuItem("Tools/Tiny Tennis/Verify Character Assets")]
    public static void VerifyFromMenu()
    {
        VerifyAll();
    }

    /// <summary>
    /// Проверка «как это увидит игра»: сцена, контроллеры, скины и подмена клипов
    /// через AnimatorOverrideController теми же именами, что использует SkinApplier.
    /// </summary>
    public static void VerifyAll()
    {
        var report = new StringBuilder();
        int problems = 0;
        try
        {
            Log(report, "=== VERIFY ===");

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            foreach (var animator in UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                string label = animator.gameObject.name;
                bool ok = animator.runtimeAnimatorController != null;
                Log(report, $"  animator '{label}' controller=" + (ok ? animator.runtimeAnimatorController.name : "<MISSING>"));
                if (!ok) problems++;

                var sr = animator.GetComponent<SpriteRenderer>();
                if (sr != null)
                    Log(report, $"    spriteRenderer sprite={(sr.sprite != null ? sr.sprite.name : "null")}");
            }

            // Контроллер игрока — база для проверки подмены
            Animator playerAnimator = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)
                .FirstOrDefault(a => a.GetComponent<PlayerController>() != null);

            AnimatorController baseController = playerAnimator != null
                ? playerAnimator.runtimeAnimatorController as AnimatorController
                : null;

            string[] keys = { "idle_north", "walking_north", "first_punch", "second_punch_north" };

            foreach (string guid in AssetDatabase.FindAssets("t:CharacterSkin", new[] { SkinsRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(path);
                if (skin == null) { problems++; continue; }

                var missing = new List<string>();
                if (skin.portrait == null) missing.Add("portrait");
                if (skin.idleClip == null) missing.Add("idleClip");
                if (skin.walkClip == null) missing.Add("walkClip");
                if (skin.hitPrimaryClip == null) missing.Add("hitPrimaryClip");
                if (skin.hitAlternateClip == null) missing.Add("hitAlternateClip");

                if (missing.Count > 0)
                {
                    Log(report, $"  [FAIL] {skin.name}: missing {string.Join(", ", missing)}");
                    problems++;
                    continue;
                }

                if (baseController == null)
                {
                    Log(report, $"  [FAIL] {skin.name}: no base controller on Player");
                    problems++;
                    continue;
                }

                var overrides = new AnimatorOverrideController(baseController);
                overrides[keys[0]] = skin.idleClip;
                overrides[keys[1]] = skin.walkClip;
                overrides[keys[2]] = skin.hitPrimaryClip;
                overrides[keys[3]] = skin.hitAlternateClip;

                bool mappingOk =
                    overrides[keys[0]] == skin.idleClip &&
                    overrides[keys[1]] == skin.walkClip &&
                    overrides[keys[2]] == skin.hitPrimaryClip &&
                    overrides[keys[3]] == skin.hitAlternateClip;

                if (!mappingOk)
                {
                    Log(report, $"  [FAIL] {skin.name}: override mapping broken");
                    problems++;
                }
                else
                {
                    Log(report, $"  ok   {skin.name} ({skin.displayName}): clips + portrait + override mapping");
                }
            }

            Log(report, $"=== VERIFY DONE, problems={problems} ===");
        }
        catch (Exception e)
        {
            problems++;
            Log(report, "!!! VERIFY FAILED: " + e);
        }
        finally
        {
            try
            {
                string logDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
                Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "tt-character-verify.log"), report.ToString(), Encoding.UTF8);
            }
            catch { /* ignore */ }

            if (Application.isBatchMode) EditorApplication.Exit(problems == 0 ? 0 : 1);
        }
    }

    public static void BuildAll()
    {
        var report = new StringBuilder();
        int exitCode = 0;
        try
        {
            Log(report, "=== TINY TENNIS: BUILD CHARACTER ASSETS ===");

            EnsureFolder(AnimsRoot);
            EnsureFolder(BaseAnimsRoot);

            ConfigureTextureImporters(report);

            var sets = CollectCharacterSets(report);
            Log(report, $"Character folders found: {sets.Count}");

            foreach (var set in sets)
            {
                BuildClipsForSet(set, report);
            }

            var baseClips = BuildBaseClips(sets, report);
            BuildControllers(baseClips, report);
            FixSkins(sets, report);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Log(report, "=== DONE ===");
        }
        catch (Exception e)
        {
            exitCode = 1;
            Log(report, "!!! FAILED: " + e);
        }
        finally
        {
            try
            {
                string logDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
                Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "tt-character-build.log"), report.ToString(), Encoding.UTF8);
            }
            catch { /* ignore */ }

            if (Application.isBatchMode) EditorApplication.Exit(exitCode);
        }
    }

    // ---------------------------------------------------------------- 1. импорт

    private static void ConfigureTextureImporters(StringBuilder report)
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
        int total = 0, sliced = 0, skipped = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal))
                continue;

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { skipped++; continue; }

            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.crunchedCompression = false;
            importer.mipmapEnabled = false;

            foreach (string platform in PlatformNames)
            {
                var settings = importer.GetPlatformTextureSettings(platform);
                settings.overridden = true;
                settings.textureCompression = TextureImporterCompression.Uncompressed;
                settings.crunchedCompression = false;
                settings.format = TextureImporterFormat.Automatic;
                importer.SetPlatformTextureSettings(settings);
            }

            if (path.StartsWith(CharsRoot + "/", StringComparison.Ordinal))
            {
                if (SliceCharacterSheet(importer, path, report)) sliced++;
                else skipped++;
            }

            importer.SaveAndReimport();
            total++;
        }

        Log(report, $"Textures configured: {total} (character sheets re-sliced: {sliced}, skipped: {skipped})");
    }

    private static bool SliceCharacterSheet(TextureImporter importer, string path, StringBuilder report)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            Log(report, $"  [WARN] cannot load texture: {path}");
            return false;
        }

        int w = texture.width, h = texture.height;
        if (w < CellSize || h < CellSize || w % CellSize != 0 || h % CellSize != 0)
        {
            Log(report, $"  [WARN] not a multiple of {CellSize}: {path} ({w}x{h})");
            return false;
        }

        string baseName = Path.GetFileNameWithoutExtension(path);
        int frames = Mathf.Max(1, w / CellSize);
        var metas = new SpriteMetaData[frames];

        for (int i = 0; i < frames; i++)
        {
            metas[i] = new SpriteMetaData
            {
                name = baseName + "_" + i,
                rect = new Rect(i * CellSize, 0f, CellSize, CellSize),
                alignment = (int)SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = Vector4.zero
            };
        }

        // Порядок важен: сначала режим, потом таблица спрайтов
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritesheet = metas;
        return true;
    }

    // ---------------------------------------------------- 2. наборы персонажей

    private static List<CharSet> CollectCharacterSets(StringBuilder report)
    {
        var result = new List<CharSet>();

        if (!AssetDatabase.IsValidFolder(CharsRoot))
        {
            Log(report, $"  [ERROR] missing folder: {CharsRoot}");
            return result;
        }

        foreach (string folder in AssetDatabase.GetSubFolders(CharsRoot))
        {
            string folderName = Path.GetFileName(folder);
            var set = new CharSet
            {
                Folder = folder,
                FolderName = folderName,
                Key = Normalize(folderName),
                Pretty = PrettyName(folderName)
            };

            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                string slot = Classify(file);
                if (slot == null) continue;

                // «north» — лицом к сетке (игрок), «south» — лицом к камере (соперник).
                // Файлы без указания стороны (например alice_idle.png) считаем южными.
                bool isNorth = file.Contains("north");
                if (isNorth) AssignSheet(set, slot, path, true);
                else AssignSheet(set, slot, path, false);
            }

            if (set.IdleSheet == null || set.WalkSheet == null ||
                set.HitPrimarySheet == null || set.HitAlternateSheet == null)
            {
                Log(report, $"  [WARN] {folderName}: incomplete NORTH sheet set " +
                            $"idle={set.IdleSheet != null} walk={set.WalkSheet != null} " +
                            $"hitP={set.HitPrimarySheet != null} hitA={set.HitAlternateSheet != null}");
            }

            if (set.SouthIdleSheet == null || set.SouthWalkSheet == null ||
                set.SouthHitPrimarySheet == null || set.SouthHitAlternateSheet == null)
            {
                Log(report, $"  [WARN] {folderName}: incomplete SOUTH sheet set " +
                            $"idle={set.SouthIdleSheet != null} walk={set.SouthWalkSheet != null} " +
                            $"hitP={set.SouthHitPrimarySheet != null} hitA={set.SouthHitAlternateSheet != null}");
            }

            result.Add(set);
        }

        return result.OrderBy(s => s.FolderName).ToList();
    }

    private static void AssignSheet(CharSet set, string slot, string path, bool north)
    {
        switch (slot)
        {
            case "idle": if (north) set.IdleSheet = path; else set.SouthIdleSheet = path; break;
            case "walk": if (north) set.WalkSheet = path; else set.SouthWalkSheet = path; break;
            case "hitp": if (north) set.HitPrimarySheet = path; else set.SouthHitPrimarySheet = path; break;
            case "hita": if (north) set.HitAlternateSheet = path; else set.SouthHitAlternateSheet = path; break;
        }
    }

    private static string Classify(string fileLower)
    {
        if (fileLower.Contains("first") && fileLower.Contains("punch")) return "hitp";
        if (fileLower.Contains("second") && fileLower.Contains("punch")) return "hita";
        if (fileLower.Contains("walk")) return "walk";
        if (fileLower.Contains("idle")) return "idle";
        return null;
    }

    // --------------------------------------------------------------- 3. клипы

    private static void BuildClipsForSet(CharSet set, StringBuilder report)
    {
        EnsureFolder(AnimsRoot + "/" + set.FolderName);

        set.Clips["idle"] = CreateClipFromSheet(
            AnimsRoot + "/" + set.FolderName + "/" + set.Pretty.Replace(" ", "") + "_Idle.anim",
            set.IdleSheet, IdleFps, true, report);

        set.Clips["walk"] = CreateClipFromSheet(
            AnimsRoot + "/" + set.FolderName + "/" + set.Pretty.Replace(" ", "") + "_Walk.anim",
            set.WalkSheet, WalkFps, true, report);

        set.Clips["hitp"] = CreateClipFromSheet(
            AnimsRoot + "/" + set.FolderName + "/" + set.Pretty.Replace(" ", "") + "_HitPrimary.anim",
            set.HitPrimarySheet, HitFps, false, report);

        set.Clips["hita"] = CreateClipFromSheet(
            AnimsRoot + "/" + set.FolderName + "/" + set.Pretty.Replace(" ", "") + "_HitAlternate.anim",
            set.HitAlternateSheet, HitFps, false, report);

        // Южные клипы — для соперника (бот смотрит в камеру)
        string stem = AnimsRoot + "/" + set.FolderName + "/" + set.Pretty.Replace(" ", "");

        set.Clips["idle_s"] = CreateClipFromSheet(stem + "_Idle_South.anim", set.SouthIdleSheet, IdleFps, true, report);
        set.Clips["walk_s"] = CreateClipFromSheet(stem + "_Walk_South.anim", set.SouthWalkSheet, WalkFps, true, report);
        set.Clips["hitp_s"] = CreateClipFromSheet(stem + "_HitPrimary_South.anim", set.SouthHitPrimarySheet, HitFps, false, report);
        set.Clips["hita_s"] = CreateClipFromSheet(stem + "_HitAlternate_South.anim", set.SouthHitAlternateSheet, HitFps, false, report);
    }

    private static AnimationClip CreateClipFromSheet(string clipPath, string sheetPath, float fps, bool loop, StringBuilder report)
    {
        if (sheetPath == null) return null;

        Sprite[] frames = LoadFramesInOrder(sheetPath);
        if (frames == null || frames.Length == 0)
        {
            Log(report, $"  [WARN] no sprites loaded from {sheetPath}");
            return null;
        }

        AnimationClip clip = CreateClip(clipPath, frames, fps, loop);
        Log(report, $"  clip {clipPath} frames={frames.Length} fps={fps} loop={loop}");
        return clip;
    }

    private static Sprite[] LoadFramesInOrder(string sheetPath)
    {
        string baseName = Path.GetFileNameWithoutExtension(sheetPath);
        var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>();

        return sprites
            .Where(s => s.name == baseName || s.name.StartsWith(baseName + "_", StringComparison.Ordinal))
            .OrderBy(s => FrameIndex(s.name, baseName))
            .ToArray();
    }

    private static int FrameIndex(string spriteName, string baseName)
    {
        if (spriteName == baseName) return 0;
        string tail = spriteName.Substring(baseName.Length + 1);
        return int.TryParse(tail, out int idx) ? idx : 0;
    }

    private static AnimationClip CreateClip(string clipPath, Sprite[] frames, float fps, bool loop)
    {
        var clip = new AnimationClip();
        clip.name = Path.GetFileNameWithoutExtension(clipPath);
        clip.frameRate = fps;
        clip.legacy = false;

        // Ровный шаг: каждый кадр висит одинаковое время, цикл замыкается сам собой.
        // Дублировать первый кадр в конце нельзя — он начинает висеть вдвое дольше.
        var sequence = new List<Sprite>(frames);

        var binding = new EditorCurveBinding
        {
            path = string.Empty,
            type = typeof(SpriteRenderer),
            propertyName = "m_Sprite"
        };

        var keys = new ObjectReferenceKeyframe[sequence.Count];
        for (int i = 0; i < sequence.Count; i++)
        {
            keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = sequence[i] };
        }

        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath) != null)
            AssetDatabase.DeleteAsset(clipPath);

        AssetDatabase.CreateAsset(clip, clipPath);
        return clip;
    }

    // --------------------------------------------------- 4. базовые клипы и контроллеры

    private static Dictionary<string, AnimationClip> BuildBaseClips(List<CharSet> sets, StringBuilder report)
    {
        var baseClips = new Dictionary<string, AnimationClip>();

        // Базовые клипы делаем из Alice (или первого персонажа) — они нужны только как
        // «оригинальные» имена в контроллере для AnimatorOverrideController.
        CharSet donor = sets.FirstOrDefault(s => s.Key == "alice") ?? sets.FirstOrDefault();
        if (donor == null)
        {
            Log(report, "  [ERROR] no donor character for base clips");
            return baseClips;
        }

        baseClips["idle_north"] = CopyClipAs(donor.IdleSheet, BaseAnimsRoot + "/idle_north.anim", IdleFps, true, report);
        baseClips["walking_north"] = CopyClipAs(donor.WalkSheet, BaseAnimsRoot + "/walking_north.anim", WalkFps, true, report);
        baseClips["first_punch"] = CopyClipAs(donor.HitPrimarySheet, BaseAnimsRoot + "/first_punch.anim", HitFps, false, report);
        baseClips["second_punch_north"] = CopyClipAs(donor.HitAlternateSheet, BaseAnimsRoot + "/second_punch_north.anim", HitFps, false, report);

        return baseClips;
    }

    private static AnimationClip CopyClipAs(string sheetPath, string clipPath, float fps, bool loop, StringBuilder report)
    {
        if (sheetPath == null) return null;
        Sprite[] frames = LoadFramesInOrder(sheetPath);
        if (frames == null || frames.Length == 0) return null;

        AnimationClip clip = CreateClip(clipPath, frames, fps, loop);
        Log(report, $"  base clip {clipPath}");
        return clip;
    }

    private static void BuildControllers(Dictionary<string, AnimationClip> baseClips, StringBuilder report)
    {
        if (baseClips.Count < 4 || baseClips.Values.Any(c => c == null))
        {
            Log(report, "  [ERROR] base clips incomplete — controllers skipped");
            return;
        }

        BuildController(AnimsRoot + "/PlayerAnimator.controller", baseClips, report);
        BuildController(AnimsRoot + "/BotAnimator.controller", baseClips, report);
    }

    private static void BuildController(string path, Dictionary<string, AnimationClip> baseClips, StringBuilder report)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
            AssetDatabase.DeleteAsset(path);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("HitPrimary", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("HitAlternate", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idle = sm.AddState("Idle", new Vector3(260f, 0f, 0f));
        idle.motion = baseClips["idle_north"];
        idle.writeDefaultValues = true;

        AnimatorState walk = sm.AddState("Walk", new Vector3(260f, 80f, 0f));
        walk.motion = baseClips["walking_north"];

        AnimatorState hitP = sm.AddState("HitPrimary", new Vector3(520f, 0f, 0f));
        hitP.motion = baseClips["first_punch"];

        AnimatorState hitA = sm.AddState("HitAlternate", new Vector3(520f, 80f, 0f));
        hitA.motion = baseClips["second_punch_north"];

        sm.defaultState = idle;

        AnimatorStateTransition idleToWalk = idle.AddTransition(walk);
        idleToWalk.hasExitTime = false;
        idleToWalk.duration = 0f;
        idleToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

        AnimatorStateTransition walkToIdle = walk.AddTransition(idle);
        walkToIdle.hasExitTime = false;
        walkToIdle.duration = 0f;
        walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

        AnimatorStateTransition anyToHitP = sm.AddAnyStateTransition(hitP);
        anyToHitP.hasExitTime = false;
        anyToHitP.duration = 0.02f;
        anyToHitP.canTransitionToSelf = true;
        anyToHitP.AddCondition(AnimatorConditionMode.If, 0f, "HitPrimary");

        AnimatorStateTransition anyToHitA = sm.AddAnyStateTransition(hitA);
        anyToHitA.hasExitTime = false;
        anyToHitA.duration = 0.02f;
        anyToHitA.canTransitionToSelf = true;
        anyToHitA.AddCondition(AnimatorConditionMode.If, 0f, "HitAlternate");

        AddReturnToIdle(hitP, idle);
        AddReturnToIdle(hitA, idle);

        EditorUtility.SetDirty(controller);
        Log(report, $"  controller {path}");
    }

    private static void AddReturnToIdle(AnimatorState from, AnimatorState to)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = true;
        t.exitTime = 1f;
        t.duration = 0.05f;
    }

    // --------------------------------------------------------------- 5. скины

    private static void FixSkins(List<CharSet> sets, StringBuilder report)
    {
        var clipsByKey = new Dictionary<string, CharSet>();
        foreach (CharSet s in sets) clipsByKey[s.Key] = s;

        Dictionary<string, Sprite> portraits = LoadPortraits(report);
        Dictionary<string, (string ru, string en)> names = LoadNames(report);

        string[] skinGuids = AssetDatabase.FindAssets("t:CharacterSkin", new[] { SkinsRoot });
        int fixedCount = 0;

        foreach (string guid in skinGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(path);
            if (skin == null) continue;

            string key = Normalize(Path.GetFileNameWithoutExtension(path).Replace("Skin", string.Empty));

            if (!clipsByKey.TryGetValue(key, out CharSet set))
            {
                Log(report, $"  [WARN] no character folder for skin {path} (key '{key}')");
                continue;
            }

            if (!set.Clips.TryGetValue("idle", out AnimationClip idle) ||
                !set.Clips.TryGetValue("walk", out AnimationClip walk) ||
                !set.Clips.TryGetValue("hitp", out AnimationClip hitP) ||
                !set.Clips.TryGetValue("hita", out AnimationClip hitA) ||
                idle == null || walk == null || hitP == null || hitA == null)
            {
                Log(report, $"  [WARN] {path}: clips incomplete, skin left untouched");
                continue;
            }

            skin.idleClip = idle;
            skin.walkClip = walk;
            skin.hitPrimaryClip = hitP;
            skin.hitAlternateClip = hitA;
            if (names.TryGetValue(set.Key, out var pair))
            {
                skin.displayNameRu = pair.ru;
                skin.displayNameEn = pair.en;
                skin.displayName = pair.ru;
            }
            else
            {
                skin.displayNameRu = set.Pretty;
                skin.displayNameEn = set.Pretty;
                skin.displayName = set.Pretty;
            }

            skin.voiceGender = FemaleVoiceKeys.Contains(set.Key) ? VoiceGender.Female : VoiceGender.Male;

            set.Clips.TryGetValue("idle_s", out AnimationClip idleS);
            set.Clips.TryGetValue("walk_s", out AnimationClip walkS);
            set.Clips.TryGetValue("hitp_s", out AnimationClip hitPS);
            set.Clips.TryGetValue("hita_s", out AnimationClip hitAS);

            skin.southIdleClip = idleS;
            skin.southWalkClip = walkS;
            skin.southHitPrimaryClip = hitPS;
            skin.southHitAlternateClip = hitAS;

            if (portraits.TryGetValue(set.Key, out Sprite portrait))
                skin.portrait = portrait;
            else
                Log(report, $"  [WARN] {path}: no portrait for '{set.Key}'");

            EditorUtility.SetDirty(skin);
            fixedCount++;
            Log(report, $"  skin {Path.GetFileName(path)} -> {set.Pretty} (portrait={(portrait != null ? portrait.name : "null")})");
        }

        Log(report, $"Skins updated: {fixedCount}/{skinGuids.Length}");
    }

    /// <summary>Читает Assets/names.txt: «папка / имя RU / имя EN».</summary>
    private static Dictionary<string, (string ru, string en)> LoadNames(StringBuilder report)
    {
        const string namesPath = "Assets/names.txt";
        var map = new Dictionary<string, (string ru, string en)>();

        if (!File.Exists(namesPath))
        {
            Log(report, $"  [WARN] нет {namesPath} — имена будут из папок");
            return map;
        }

        int count = 0;
        foreach (string raw in File.ReadAllLines(namesPath))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            string[] parts = line.Split('/');
            if (parts.Length < 3) continue;

            string key = Normalize(parts[0]);
            string ru = parts[1].Trim();
            string en = parts[2].Trim();
            if (key.Length == 0 || ru.Length == 0 || en.Length == 0) continue;

            map[key] = (ru, en);
            count++;
        }

        Log(report, $"Имена из names.txt: {count}");
        return map;
    }

    private static Dictionary<string, Sprite> LoadPortraits(StringBuilder report)
    {
        var result = new Dictionary<string, Sprite>();
        if (!AssetDatabase.IsValidFolder(PortraitsRoot)) return result;

        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PortraitsRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

            var sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (sprite == null)
            {
                Log(report, $"  [WARN] portrait has no sprite: {path}");
                continue;
            }

            string fileName = Path.GetFileNameWithoutExtension(path);
            if (fileName.EndsWith("_ava", StringComparison.OrdinalIgnoreCase))
                fileName = fileName.Substring(0, fileName.Length - 4);

            string key = Normalize(fileName);
            if (!result.ContainsKey(key)) result[key] = sprite;
            else Log(report, $"  [WARN] duplicate portrait key '{key}': {path}");
        }

        return result;
    }

    // ---------------------------------------------------------------- утилиты

    private static string Normalize(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (char c in value)
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    private static string PrettyName(string folderName)
    {
        var parts = folderName.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            parts[i] = p.Length <= 1 ? p.ToUpperInvariant() : char.ToUpperInvariant(p[0]) + p.Substring(1);
        }
        return string.Join(" ", parts);
    }

    private static void EnsureFolder(string assetFolder)
    {
        if (string.IsNullOrEmpty(assetFolder) || AssetDatabase.IsValidFolder(assetFolder)) return;

        string parent = Path.GetDirectoryName(assetFolder).Replace('\\', '/');
        string leaf = Path.GetFileName(assetFolder);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    private static void Log(StringBuilder report, string message)
    {
        report.AppendLine(message);
        Debug.Log("[TT-BUILD] " + message);
    }
}
