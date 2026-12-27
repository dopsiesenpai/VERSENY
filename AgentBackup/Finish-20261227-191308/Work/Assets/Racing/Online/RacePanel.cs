using UnityEngine;
using UnityEngine.InputSystem;
using System;

public sealed class RacePanel : MonoBehaviour
{
    OnlineSessionController session;
    string input = "";
    bool menu;
    float copied;
    GUIStyle label, button, field;
    static readonly Color Ink = new(.065f, .055f, .09f, .97f);
    static readonly Color Dim = new(.17f, .15f, .2f);
    static readonly Color Red = new(.82f, .075f, .20f);
    static readonly Color Cream = new(1, .945f, .86f);
    public static readonly Color[] Colors = {
        new(1,.32f,.36f), new(.18f,.85f,1), new(1,.73f,.18f), new(.55f,1,.55f)
    };

    void Awake() => session = GetComponent<OnlineSessionController>();

    void Update()
    {
        if (!session.Visible) { menu = false; return; }
        if (!session.InRace) menu = false;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            if (session.InRace && RaceRoom.Active && !RaceRoom.Active.Finished) menu = !menu;
            else if (!session.Busy) session.Leave();
        }
        if (menu || !session.InRace || RaceRoom.Active?.Finished == true)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    void Box(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void Text(float x, float y, float width, string value, int size, Color color, bool right = false)
    {
        label.fontSize = size;
        label.normal.textColor = color;
        label.alignment = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        GUI.Label(new Rect(x, y, width, 36), value, label);
    }

    bool Action(float x, float y, float width, string text, bool primary = false, bool active = true)
    {
        Rect r = new(x, y, width, 48);
        bool hover = active && r.Contains(Event.current.mousePosition);
        Box(r, !active ? Dim * .7f : hover ? new Color(.95f, .18f, .27f) : primary ? Red : Dim);
        button.normal.textColor = active ? Cream : Color.gray;
        return active ? GUI.Button(r, text, button) : Disabled(r, text);
    }

    bool Disabled(Rect r, string text) { GUI.Label(r, text, button); return false; }

    void OnGUI()
    {
        if (!session.Visible) return;
        label ??= new GUIStyle(GUIStyle.none) { fontStyle = FontStyle.Bold };
        button ??= new GUIStyle(GUIStyle.none) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 16 };
        field ??= new GUIStyle(GUI.skin.textField) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        var old = GUI.matrix;
        int depth = GUI.depth;
        GUI.depth = -100;
        float s = Mathf.Min(Screen.width / 840f, Screen.height / 690f);
        float w = Screen.width / s, h = Screen.height / s;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        var room = RaceRoom.Active;
        if (session.InRace && room && !room.Finished && !menu && !session.Busy)
        {
            Box(new Rect(w - 248, 20, 228, 52), Ink);
            Text(w - 232, 28, 120, "P" + room.Place + "  /  " + room.Count, 22, Cream);
            Text(w - 144, 28, 108, room.Remaining, 13, Colors[2], true);
        }
        else
        {
            Box(new Rect(0, 0, w, h), new Color(.015f, .015f, .035f, .54f));
            GUI.BeginGroup(new Rect((w - 540) / 2, (h - 480) / 2, 540, 480));
            Box(new Rect(0, 0, 540, 480), Ink);
            Box(new Rect(0, 0, 5, 480), Red);
            Text(34, 17, 465, "MIDNIGHT RIDGE     /     PRIVATE RACE", 14, Colors[0]);
            if (session.Busy) Text(34, 170, 470, session.Status, 20, Cream);
            else if (!room) Entry();
            else if (menu && !room.Finished)
            {
                Text(34, 80, 470, "RACE MENU", 26, Cream);
                Text(34, 128, 470, "Online racing continues while this menu is open.", 14, Colors[2]);
                if (Action(34, 240, 472, "RESUME", true)) menu = false;
                if (Action(34, 308, 472, room.IsServer ? "HOME / END ROOM FOR EVERYONE" : "HOME / LEAVE RACE")) session.Leave();
            }
            else Roster(room);
            GUI.EndGroup();
        }
        GUI.depth = depth;
        GUI.matrix = old;
    }

    void Entry()
    {
        Text(34, 60, 470, "RACE WITH FRIENDS", 30, Cream);
        Text(34, 101, 470, "2 - 4 DRIVERS     /     NO CONTACT     /     R33 RIDGE", 14, Color.gray);
        if (Action(34, 158, 472, "HOST RACE", true)) session.Connect("");
        Text(34, 222, 470, "HAVE A ROOM CODE?", 13, Cream);
        input = GUI.TextField(new Rect(34, 262, 254, 48), input, 16, field).Trim().ToUpperInvariant();
        if (Action(300, 262, 206, "JOIN RACE", false, input.Length > 0)) session.Connect(input);
        Text(34, 332, 472, session.Status, 14, Colors[2]);
        if (Action(34, 398, 472, "BACK TO MODES")) session.Leave();
    }

    void Roster(RaceRoom room)
    {
        bool lobby = room.Stage == RaceStage.Waiting;
        bool results = room.Stage == RaceStage.Results;
        if (lobby)
        {
            Text(34, 60, 302, "CODE   " + session.Code, 25, Cream);
            if (Action(344, 53, 162, Time.unscaledTime < copied ? "COPIED" : "COPY CODE"))
            {
                GUIUtility.systemCopyBuffer = session.Code;
                copied = Time.unscaledTime + 1.5f;
            }
        }
        else Text(34, 60, 470, results ? "RACE RESULTS" : room.Finished ? "FINISHED" : "ASSEMBLING GRID", 28, Cream);
        for (int i = 0; i < room.Count; i++)
        {
            var row = room.Ordered(i);
            float y = 124 + 49 * i;
            Box(new Rect(34, y, 472, 42), Dim);
            string place = results ? (i + 1) + ".   " : "";
            Text(48, y + 3, 280, place + "DRIVER " + (row.slot + 1) + (row.id == room.LocalId ? "    / YOU" : "") + (row.id == 0 ? "    / HOST" : ""), 15, Colors[row.slot]);
            Text(336, y + 3, 156, lobby ? (row.ready ? "READY" : "WAITING") : row.Result, 16, Cream, true);
        }
        Text(34, 330, 472, lobby ? "ALL DRIVERS MUST BE READY" : results ? "HOST CAN RETURN EVERYONE TO THE ROOM" : room.Remaining, 13, Colors[2]);
        if (Action(34, 398, 124, room.IsServer ? "END ROOM" : "LEAVE")) session.Leave();
        if (lobby)
        {
            if (Action(170, 398, 158, room.Mine.ready ? "UNREADY" : "READY", true)) room.ToggleReady();
            if (Action(340, 398, 166, "START", true, room.IsServer && room.CanStart)) room.StartRace();
        }
        if (results && room.IsServer && Action(170, 398, 336, "REMATCH", true)) room.Rematch();
    }
}
