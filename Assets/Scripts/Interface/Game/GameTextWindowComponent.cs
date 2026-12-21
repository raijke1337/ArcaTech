using System.Collections;
using System.Collections.Generic;
using Arcatech.Audio;
using Arcatech.Texts;
using Arcatech.Units.Control;
using KBCore.Refs;
using SpankyBoy.JuiceUI.Free;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Arcatech.UI.MessageUI;

public class GameTextWindowComponent : ValidatedMonoBehaviour
{
    [SerializeField] float letterDelay = .03f;
    [SerializeField] float fullTextDuration = 1.276f;
    [SerializeField] bool allowSkip = true;
    [SerializeField, Self] PanelAnimator animator;
    readonly Queue<DialoguePart> queue = new();
    static GameTextWindowComponent console;
    RectTransform root;
    Image rule, cursor;
    Arcatech.UI.TerminalShellGraphic surface;
    GameObject headset;
    TextMeshProUGUI title, body, prompt, icon;
    CanvasGroup content;
    bool running, skip, close;
    public bool IsRevealing { get; private set; }
    public int QueueSize => queue.Count;
    public void ClearQueue() => queue.Clear();
    public void SkipCurrentText() => skip = allowSkip && IsRevealing;

    public static bool ConsumeConsoleInput()
    {
        if (!console || !console.isActiveAndEnabled) return false;
        if (console.IsRevealing) console.SkipCurrentText();
        else console.close = true;
        return true;
    }

    void Build()
    {
        Prepare(this);
        root = (RectTransform)transform;
        surface = Shell(root);
        content = surface.gameObject.AddComponent<CanvasGroup>();
        var p = surface.transform;
        icon = Label(p,24,8,48,40,28,">_");
        icon.color = Cyan;
        headset = Headset(p);
        title = Label(p,80,8,480,40,24,"");
        title.fontStyle = FontStyles.Bold;
        rule = Bar(p,"Signal",24,56,600,2,Cyan);
        body = Label(p,24,64,600,80,26,"");
        prompt = Label(p,24,0,600,32,21,"");
        prompt.alignment = TextAlignmentOptions.MidlineRight;
        cursor = Bar(p,"Cursor",24,0,8,16,Cyan);
    }

    Rect lastFrame;

    void Layout(DialoguePart part, string line)
    {
        if (!root) Build();
        bool thought = part.ResolvedStyle == DialogueStyle.Thought;
        bool terminal = part.ResolvedStyle == DialogueStyle.Console;
        lastFrame = SafeFrame(root);
        float w = Mathf.Clamp(Mathf.Floor((lastFrame.width - 48) / 8) * 8, 320, 704);
        float left = thought ? 80 : 24;
        float width = w-left-24;
        title.text = terminal ? "ARCA  /  " + (part.Character ? part.Character.CharacterName : "CONSOLE") :
            thought && (!part.Character || part.Character.DefaultStyle == DialogueStyle.Thought) ? "TAYLA" : part.Character ? part.Character.CharacterName : "ARCA";
        title.rectTransform.sizeDelta = new Vector2(w-104,40);
        icon.text = terminal ? ">_" : "//";
        icon.fontSize = 28;
        body.fontStyle = thought ? FontStyles.Italic : FontStyles.Normal;
        body.text = line;
        body.maxVisibleCharacters = int.MaxValue;
        float h = Grid(Mathf.Max(40,body.GetPreferredValues(line,width,Mathf.Infinity).y+8));
        float height = h+(terminal ? 120 : 88);
        root.anchorMin = root.anchorMax = new Vector2(.5f,.5f);
        root.pivot = terminal ? new Vector2(.5f,.5f) : new Vector2(.5f,0);
        float bottom = Mathf.Min(80, Mathf.Max(24,lastFrame.height - height - 24));
        root.anchoredPosition = terminal ? lastFrame.center : new Vector2(lastFrame.center.x,lastFrame.yMin + bottom);
        float scale = Mathf.Min(1, (lastFrame.width - 48) / w,
            (lastFrame.height - (terminal ? 48 : bottom + 24)) / height);
        root.localScale = Vector3.one * Mathf.Max(0,scale);
        root.sizeDelta = new Vector2(w,height);
        headset.SetActive(thought);
        icon.enabled = !thought;
        surface.rectTransform.sizeDelta = root.sizeDelta;
        surface.color = thought ? new Color32(12,21,32,208) : Surface;
        body.rectTransform.anchoredPosition = new Vector2(left,-64);
        body.rectTransform.sizeDelta = new Vector2(width,h);
        rule.rectTransform.anchoredPosition = new Vector2(left,-56);
        rule.rectTransform.sizeDelta = new Vector2(width,2);
        prompt.enabled = terminal;
        prompt.rectTransform.anchoredPosition = new Vector2(24,48-height);
        prompt.rectTransform.sizeDelta = new Vector2(w-48,32);
        cursor.rectTransform.anchoredPosition = new Vector2(24,40-height);
        cursor.enabled = terminal;
        body.ForceMeshUpdate();
    }

    public void ShowDialogue(DialoguePart part)
    {
        if (!part) return;
        if (running && !part.IsForcedDialogue) queue.Enqueue(part);
        else ForceShowDialogue(part);
    }

    public void ForceShowDialogue(DialoguePart part)
    {
        if (!part) return;
        StopAllCoroutines();
        gameObject.SetActive(true);
        if (!animator.IsShownOrShowing) animator.Show();
        running = true;
        StartCoroutine(Play(part));
    }

    IEnumerator Play(DialoguePart part)
    {
        while (part)
        {
            var line = part.Dialogue;
            if (line != null)
            {
                if (line.TryGetVoiceLine(out var voice)) AudioEvents.Play(voice);
                Layout(part,line.Text ?? "");
                bool terminal = part.ResolvedStyle == DialogueStyle.Console;
                bool thought = part.ResolvedStyle == DialogueStyle.Thought;
                console = terminal ? this : null;
                close = skip = false;
                int count = body.textInfo.characterCount;
                float age = 0;
                var action = PlayerInputGateway.Instance?.Actions?.FindAction("Game/Interact");
                InputDeviceKind? lastDevice = null;
                do
                {
                    if (SafeFrame(root) != lastFrame) Layout(part,line.Text ?? "");
                    float f = thought ? Mathf.Clamp01(age/.22f) : 1;
                    rule.rectTransform.localScale = new Vector3(f,1,1);
                    content.alpha = f;
                    body.maxVisibleCharacters = thought || skip || letterDelay <= 0 ? count : Mathf.FloorToInt(age/letterDelay);
                    IsRevealing = body.maxVisibleCharacters < count;
                    if (terminal)
                    {
                        cursor.enabled = age % 1 < .55f;
                        var device = PlayerInputGateway.Instance?.ActiveDeviceKind ?? InputDeviceKind.KeyboardMouse;
                        if (lastDevice != device)
                        {
                            lastDevice = device;
                            prompt.text = "[ " + action?.GetBindingDisplayString(group:device == InputDeviceKind.Gamepad ? "GamePad" : "KBM") + " ]  Close";
                        }
                        if (close) break;
                        if (action == null || !action.enabled)
                        {
                            prompt.text = "[ Enter / A ]  Close";
                            if (Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                                Gamepad.current?.buttonSouth.wasPressedThisFrame == true) close = true;
                        }
                    }
                    else if (!IsRevealing && age >= Mathf.Max(2.5f,count*.055f+fullTextDuration)) break;
                    yield return null;
                    age += Time.deltaTime;
                } while (true);
            }
            else yield return null;
            part = queue.Count > 0 ? queue.Dequeue() : part.NextDialogue;
        }
        console = null;
        running = false;
        animator.Hide();
    }

    void OnDisable()
    {
        StopAllCoroutines();
        if (console == this) console = null;
        running = IsRevealing = false;
        queue.Clear();
    }
}
