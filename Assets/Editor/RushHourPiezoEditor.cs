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
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("cakeTriggerMg"), new GUIContent("Cake Trigger (mg)", "Raise the threshold to reduce sensitivity."));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("trayAxisRotation"));
        serializedObject.ApplyModifiedProperties();
#if UNITY_EDITOR_WIN
        piezo.ShowPadReadings = EditorGUILayout.Toggle("Show readings in Game", piezo.ShowPadReadings);
#endif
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
        string left = piezo.LeftPadStatus, right = piezo.RightPadStatus;
        if (left != null || right != null)
        {
            EditorGUILayout.LabelField("Amplitude from baseline (0–16383)", EditorStyles.miniLabel);
            EditorGUILayout.HelpBox($"Left (A1)    {left ?? "Waiting…"}\nRight (A0)    {right ?? "Waiting…"}", MessageType.None);
            using (new EditorGUI.DisabledScope(!piezo.CanRecalibrate))
            {
                if (GUILayout.Button(new GUIContent("Recalibrate resting pads", "Keep both pads still until calibration finishes.")))
                    piezo.RequestCalibration();
            }
        }
        string hit = "None";
        if (piezo.LastHitSide != 0)
        {
            string side = piezo.LastHitSide < 0 ? "Left pad (A)" : "Right pad (D)";
            hit = $"{side}    {Time.unscaledTime - piezo.LastHitTime:0.0}s ago";
        }
        EditorGUILayout.LabelField("Last hit", hit);
        string cakeStatus = piezo.CakeSensorStatus;
        if (cakeStatus != null)
        {
            EditorGUILayout.LabelField("Cake accelerometer", cakeStatus);
            if (GUILayout.Button("Zero tray tilt")) piezo.ZeroTrayTilt();
            float lastCakeHit = piezo.LastCakeHitTime;
            EditorGUILayout.LabelField("Last cake trigger", float.IsNegativeInfinity(lastCakeHit)
                ? "None" : $"{Time.unscaledTime - lastCakeHit:0.0}s ago");
        }
        using (new EditorGUI.DisabledScope(!piezo.IsConnected))
        {
            if (GUILayout.Button("Test right pad (3 seconds)")) piezo.RequestMatTest();
        }
        EditorGUILayout.HelpBox(piezo.MatTestStatus, MessageType.None);
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
