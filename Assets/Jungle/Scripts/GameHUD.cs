using UnityEngine;

/// <summary>HUD minimal : compteur de cristaux + message de fin de niveau.</summary>
public class GameHUD : MonoBehaviour
{
    GUIStyle style, big;
    float startTime, endTime = -1f;

    void Start() { startTime = Time.time; }

    void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * 0.035f), fontStyle = FontStyle.Bold };
            big = new GUIStyle(style) { fontSize = Mathf.RoundToInt(Screen.height * 0.07f), alignment = TextAnchor.MiddleCenter };
        }

        Shadowed(new Rect(24, 16, 600, 60), $"Cristaux : {Collectible.Collected} / {Collectible.Total}", style);

        if (Checkpoint.LevelComplete)
        {
            if (endTime < 0f) endTime = Time.time;
            float t = endTime - startTime;
            Shadowed(new Rect(0, Screen.height * 0.3f, Screen.width, 100), "Niveau terminé !", big);
            Shadowed(new Rect(0, Screen.height * 0.3f + 90, Screen.width, 60),
                $"Temps : {(int)(t / 60)}:{t % 60:00.0}   —   Cristaux : {Collectible.Collected} / {Collectible.Total}",
                new GUIStyle(style) { alignment = TextAnchor.MiddleCenter });
        }
    }

    static void Shadowed(Rect r, string text, GUIStyle s)
    {
        var old = s.normal.textColor;
        s.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, s);
        s.normal.textColor = new Color(1f, 0.97f, 0.85f);
        GUI.Label(r, text, s);
        s.normal.textColor = old;
    }
}
