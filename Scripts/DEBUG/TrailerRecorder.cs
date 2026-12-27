#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor-only trailer footage recorder (not in the APK). Plays a small shot script inside the real game and records
/// the Game view as a JPG frame sequence at a fixed rate: while recording, Time.captureFramerate fixes the game
/// clock, so every frame is captured however slow the editor is (the game's own sound is not recorded; the trailer
/// has its own mix). Frames: &lt;folder&gt;/f_00001.jpg …; log.txt; "DONE" when the script ends.
///
/// Script: one step per line (# = comment):
///   wait S                 wait S seconds of game time
///   waitdialogue           until the quest dialogue is running
///   waitline               until the current line has finished typing
///   waitchoices            until the answer cards are up
///   advance                next line (tap on the dialogue)
///   choose right|soft|reckless   pick an answer of that kind
///   skipcutscene           skip a playing main-quest cutscene
///   dismissintro           dismiss the main-quest title card
///   suspicion N            set the suspicion meter (and the save) to N
///   rec / stop             start / stop recording frames
///   click Name             press the Button on the GameObject called Name
///   end                    finish (also the end of the script)
/// </summary>
public class TrailerRecorder : MonoBehaviour
{
    public static string Status = "idle";
    public static string Folder;

    private int fps = 30, frame;
    private bool recording;
    private readonly StringBuilder log = new StringBuilder();
    private List<string> steps;
    private float jpgQuality = 92;

    public static TrailerRecorder Run(string folder, int fps, string script)
    {
        Directory.CreateDirectory(folder);
        foreach (var f in Directory.GetFiles(folder, "f_*.jpg")) File.Delete(f);
        var go = new GameObject("TrailerRecorder");
        DontDestroyOnLoad(go);
        var r = go.AddComponent<TrailerRecorder>();
        Folder = folder;
        r.fps = fps;
        r.steps = new List<string>(script.Replace("\r", "").Split('\n'));
        Status = "running";
        r.StartCoroutine(r.Director());
        r.StartCoroutine(r.Capture());
        return r;
    }

    private void Log(string s)
    {
        log.AppendLine($"{Time.realtimeSinceStartup,8:0.00} game {Time.time,7:0.00} frame {frame,5}  {s}");
        try { File.WriteAllText(Path.Combine(Folder, "log.txt"), log.ToString()); } catch { }
    }

    private IEnumerator Capture()
    {
        var eof = new WaitForEndOfFrame();
        while (true)
        {
            yield return eof;
            if (!recording) continue;
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            frame++;
            File.WriteAllBytes(Path.Combine(Folder, $"f_{frame:00000}.jpg"), tex.EncodeToJPG((int)jpgQuality));
            Destroy(tex);
        }
    }

    private static object Get(object o, string field) =>
        o?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(o);

    private MainQuestDialogueManager Dm => FindAnyObjectByType<MainQuestDialogueManager>();

    private IEnumerator Until(Func<bool> ok, string what, float timeoutReal = 90f)
    {
        float t0 = Time.realtimeSinceStartup;
        while (!ok())
        {
            if (Time.realtimeSinceStartup - t0 > timeoutReal) { Log("TIMEOUT waiting for " + what); yield break; }
            yield return null;
        }
    }

    private IEnumerator Director()
    {
        foreach (var raw in steps)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            string[] p = line.Split(new[] { ' ' }, 2);
            string verb = p[0].ToLowerInvariant(), arg = p.Length > 1 ? p[1].Trim() : "";
            Log("> " + line);
            switch (verb)
            {
                case "wait":
                    yield return new WaitForSeconds(float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture));
                    break;
                case "waitdialogue":
                    yield return Until(() => Dm != null && Dm.IsDialogueActive(), "dialogue");
                    break;
                case "waitline":
                    yield return Until(() => Dm != null && !(bool)(Get(Dm, "isTyping") ?? false), "line typed");
                    break;
                case "waitchoices":
                    yield return Until(() =>
                    {
                        var dm = Dm; if (dm == null) return false;
                        var list = Get(dm, "currentActiveChoices") as IList;
                        return list != null && list.Count > 0 && !(bool)(Get(dm, "isTyping") ?? false);
                    }, "choices");
                    break;
                case "advance":
                    Dm?.OnDialoguePanelClicked();
                    break;
                case "choose":
                    Choose(arg);
                    break;
                case "skipcutscene":
                {
                    var c = FindAnyObjectByType<Lampara.Quests.MainQuestCutscene>();
                    if (c != null) typeof(Lampara.Quests.MainQuestCutscene).GetMethod("OnSkip", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(c, null);
                    Log(c != null ? "cutscene skipped" : "no cutscene playing");
                    break;
                }
                case "dismissintro":
                {
                    var s = FindAnyObjectByType<SubQuestSequenceManager>();
                    s?.GetType().GetField("introDismissed", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(s, true);
                    break;
                }
                case "suspicion":
                {
                    int v = int.Parse(arg);
                    if (GameManager.Instance != null && GameManager.Instance.currentData != null) GameManager.Instance.currentData.currentSuspicion = v;
                    var m = FindAnyObjectByType<SuspicionMeter>();
                    if (m != null) m.SetSuspicion(v, true);
                    break;
                }
                case "rec":
                    Time.captureFramerate = fps;
                    recording = true;
                    Log($"recording at {fps} fps");
                    break;
                case "stop":
                    recording = false;
                    Time.captureFramerate = 0;
                    Log($"stopped: {frame} frames");
                    break;
                case "click":
                {
                    var go = GameObject.Find(arg);
                    var b = go != null ? go.GetComponentInChildren<Button>() : null;
                    if (b != null) b.onClick.Invoke();
                    Log(b != null ? "clicked " + arg : "no button " + arg);
                    break;
                }
                case "end":
                    goto done;
                default:
                    Log("unknown step: " + line);
                    break;
            }
        }
        done:
        recording = false;
        Time.captureFramerate = 0;
        Log($"DONE ({frame} frames)");
        Status = "done";
    }

    private void Choose(string kind)
    {
        var dm = Dm;
        var list = Get(dm, "currentActiveChoices") as IList;
        if (dm == null || list == null || list.Count == 0) { Log("no choices to pick"); return; }
        int pick = -1;
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            bool ok = (bool)c.GetType().GetField("isCorrect").GetValue(c);
            int pen = (int)c.GetType().GetField("penalty").GetValue(c);
            string text = (string)c.GetType().GetField("text").GetValue(c);
            bool match = kind == "right" ? ok : kind == "reckless" ? !ok && pen >= 20 : !ok && pen < 20;
            Log($"   choice {i}: {(ok ? "right" : pen >= 20 ? "reckless" : "soft")} ({pen}) {text}");
            if (match && pick < 0) pick = i;
        }
        if (pick < 0) pick = 0;
        if (pick == 0) dm.OnChooseA(); else if (pick == 1) dm.OnChooseB(); else dm.OnChooseC();
        Log($"chose {pick} ({kind})");
    }

    private void OnDestroy()
    {
        Time.captureFramerate = 0;
    }
}
#endif
