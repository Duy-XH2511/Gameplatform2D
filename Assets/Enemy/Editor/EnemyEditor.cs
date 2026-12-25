using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

[CustomEditor(typeof(Enemy)), CanEditMultipleObjects]
public sealed class EnemyEditor : Editor
{
    private readonly BoxBoundsHandle boxHandle = new BoxBoundsHandle
    {
        axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Y
    };

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var size = serializedObject.FindProperty("attackBoxSize");
        bool customBox = !size.hasMultipleDifferentValues && size.vector2Value.x > 0f && size.vector2Value.y > 0f;
        if (customBox)
        {
            EditorGUILayout.HelpBox(
                "Red box = damage area. Edit Attack Box Size / Attack Box Offset, or drag the red handles in Scene.",
                MessageType.Info);
            if (GUILayout.Button("Edit Damage Area in Scene") && SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.Frame(((Enemy)target).AttackBounds, true);
        }

        var property = serializedObject.GetIterator();
        bool children = true;
        while (property.NextVisible(children))
        {
            children = false;
            if (customBox && property.name == "attackRange")
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Attack", EditorStyles.boldLabel);
                continue;
            }
            if (customBox && property.name == "attackVerticalTolerance") continue;
            using (new EditorGUI.DisabledScope(property.name == "m_Script"))
                EditorGUILayout.PropertyField(property, true);
        }
        if (serializedObject.ApplyModifiedProperties()) SceneView.RepaintAll();
    }

    private void OnSceneGUI()
    {
        if (targets.Length != 1) return;
        var enemy = (Enemy)target;
        serializedObject.Update();
        Vector2 size = serializedObject.FindProperty("attackBoxSize").vector2Value;
        if (size.x <= 0f || size.y <= 0f) return;

        Bounds bounds = enemy.AttackBounds;
        boxHandle.center = bounds.center;
        boxHandle.size = bounds.size;
        boxHandle.SetColor(new Color(1f, .2f, .15f));
        EditorGUI.BeginChangeCheck();
        boxHandle.DrawHandle();
        Vector3 centre = Handles.PositionHandle(boxHandle.center, Quaternion.identity);
        centre.z = bounds.center.z;
        if (EditorGUI.EndChangeCheck())
            ApplyBounds(enemy, new Bounds(centre, boxHandle.size));
        Handles.Label(enemy.AttackBounds.max, "Damage Area");
    }

    private void ApplyBounds(Enemy enemy, Bounds bounds)
    {
        Vector3 scale = enemy.transform.lossyScale;
        if (Mathf.Abs(scale.x) < .0001f || Mathf.Abs(scale.y) < .0001f) return;
        Vector3 centre = enemy.transform.InverseTransformPoint(bounds.center);
        Undo.RecordObject(enemy, "Edit Damage Area");
        serializedObject.Update();
        serializedObject.FindProperty("attackBoxSize").vector2Value = new Vector2(
            Mathf.Max(.01f, bounds.size.x / Mathf.Abs(scale.x)),
            Mathf.Max(.01f, bounds.size.y / Mathf.Abs(scale.y)));
        serializedObject.FindProperty("attackBoxOffset").vector2Value =
            new Vector2(centre.x * enemy.AttackFacingDirection, centre.y);
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(enemy);
        SceneView.RepaintAll();
    }
}
