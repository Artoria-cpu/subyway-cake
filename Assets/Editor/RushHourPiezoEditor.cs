using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RushHourPiezo))]
public sealed class RushHourPiezoEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (!Application.isPlaying)
        {
            DrawDefaultInspector();
            return;
        }

        var piezo = (RushHourPiezo)target;
        var rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent("Serial port"));
        var selected = string.IsNullOrEmpty(piezo.SelectedPort) ? "Disconnected" : piezo.SelectedPort;
        if (EditorGUI.DropdownButton(rect, new GUIContent(selected), FocusType.Keyboard))
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Disconnect"), string.IsNullOrEmpty(piezo.SelectedPort), () => piezo.SelectPort(""));
            foreach (string port in RushHourPiezo.GetPortNames())
                menu.AddItem(new GUIContent(port), port == piezo.SelectedPort, () => piezo.SelectPort(port));
            menu.DropDown(rect);
        }

        EditorGUILayout.LabelField("Status", piezo.Status);
        string hit = "None";
        if (piezo.LastHitSide != 0)
        {
            string side = piezo.LastHitSide < 0 ? "Left pad (A)" : "Right pad (D)";
            hit = $"{side}    {Time.unscaledTime - piezo.LastHitTime:0.0}s ago";
        }
        EditorGUILayout.LabelField("Last hit", hit);
        using (new EditorGUI.DisabledScope(!piezo.IsConnected))
        {
            if (GUILayout.Button("Test left pad (3 seconds)")) piezo.RequestMatTest();
        }
        EditorGUILayout.HelpBox(piezo.MatTestStatus, MessageType.None);
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
