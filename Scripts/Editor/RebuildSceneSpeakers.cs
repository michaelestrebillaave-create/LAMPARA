using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RebuildSceneSpeakers
{
    private const string MenuPath = "Tools/LAMPARA/Rebuild Scene Speakers";

    [MenuItem(MenuPath)]
    public static void RebuildActiveSceneMenu()
    {
        string result = RebuildActiveScene();
        Debug.Log(result);
    }

    public static string RebuildActiveScene()
    {
        var dialogueManager = Object.FindFirstObjectByType<MainQuestDialogueManager>();
        if (dialogueManager == null)
        {
            return "[RebuildSceneSpeakers] ERROR: MainQuestDialogueManager not found in active scene.";
        }

        int mqId = -1;
        var seq = Object.FindFirstObjectByType<SubQuestSequenceManager>();
        if (seq != null)
        {
            mqId = seq.mainQuestID;
        }
        else
        {
            var match = Regex.Match(SceneManager.GetActiveScene().name, @"MQ(\d+)");
            if (match.Success)
            {
                int.TryParse(match.Groups[1].Value, out mqId);
            }
        }

        if (mqId != 5 && mqId != 6 && mqId != 7)
        {
            return $"[RebuildSceneSpeakers] SKIPPED: Scene is MQ{mqId}. Tool is restricted to MQ5, MQ6, and MQ7 only.";
        }

        string rootName = $"[NPCs_MQ{mqId}]";
        GameObject npcRoot = GameObject.Find(rootName);
        if (npcRoot == null)
        {
            return $"[RebuildSceneSpeakers] ERROR: Root GameObject '{rootName}' not found.";
        }

        var scene = SceneManager.GetActiveScene();
        Undo.RecordObject(dialogueManager, "Rebuild Scene Speakers");

        dialogueManager.sceneSpeakers.Clear();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[RebuildSceneSpeakers] Rebuilding MQ{mqId} from '{rootName}':");

        for (int i = 0; i < npcRoot.transform.childCount; i++)
        {
            Transform child = npcRoot.transform.GetChild(i);
            GameObject childGo = child.gameObject;

            string speakerName = MapSpeakerName(childGo.name);
            Animator anim = childGo.GetComponentInChildren<Animator>(true);
            Transform bone = FindBoneTarget(child);

            var entry = new NPCSpeakerTarget
            {
                speakerName = speakerName,
                npcObject = childGo,
                boneToTrack = bone,
                customFramingOffset = Vector3.zero,
                animator = anim
            };

            dialogueManager.sceneSpeakers.Add(entry);

            sb.AppendLine($"  - '{childGo.name}' -> speakerName: '{speakerName}', " +
                          $"animator: {(anim != null ? anim.name : "NULL")}, " +
                          $"boneToTrack: {(bone != null ? bone.name : "NULL")}");
        }

        EditorUtility.SetDirty(dialogueManager);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        sb.AppendLine($"[RebuildSceneSpeakers] Saved {dialogueManager.sceneSpeakers.Count} entries to {scene.name}.");
        return sb.ToString();
    }

    public static string MapSpeakerName(string goName)
    {
        string stripped = Regex.Replace(goName, @"^SQ\d+_", "", RegexOptions.IgnoreCase).Trim();

        switch (stripped)
        {
            case "BenZayb":
                return "Ben-Zayb";
            case "DonTimoteoPelaez":
                return "Don Timoteo Pelaez";
            case "PadreSalvi":
                return "Padre Salvi";
            case "PadreFlorentino":
                return "Padre Florentino";
            case "SimounEscaping":
                return "Simoun";
            case "Simoun_Wounded":
                return "Simoun";
            case "GuardiaCivil_PatrolA":
                return "Guardia Civil";
            case "GuardiaCivil_PatrolB":
                return "Guardia Civil";
            case "Informant":
                return "Informant";
            case "Servant":
                return "Servant";
            case "Guest":
                return "Guest";
            case "Basilio":
                return "Basilio";
            default:
                return Regex.Replace(stripped, "(\\B[A-Z])", " $1").Trim();
        }
    }

    public static Transform FindBoneTarget(Transform root)
    {
        if (root == null) return null;

        Transform head = root.Find("mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:Neck/mixamorig:Head");
        if (head != null) return head;

        var allChildren = root.GetComponentsInChildren<Transform>(true);
        foreach (var t in allChildren)
        {
            string ln = t.name.ToLower();
            if (ln.EndsWith(":head") || ln == "head")
                return t;
        }

        foreach (var t in allChildren)
        {
            string ln = t.name.ToLower();
            if (ln.EndsWith(":neck") || ln == "neck")
                return t;
        }

        Transform spine = root.Find("mixamorig:Hips/mixamorig:Spine");
        if (spine != null) return spine;

        return root;
    }
}
