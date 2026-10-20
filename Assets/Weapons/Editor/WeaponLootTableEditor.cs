using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(WeaponLootTable))]
public sealed class WeaponLootTableEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var table = (WeaponLootTable)target;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Actual Drop Chances", EditorStyles.boldLabel);
        foreach (WeaponRarity rarity in System.Enum.GetValues(typeof(WeaponRarity)))
            EditorGUILayout.LabelField(rarity.ToString(), (table.GetProbability(rarity) * 100d).ToString("0.##") + "%");
        EditorGUILayout.HelpBox("Choose a rarity by weight, then choose equally among its valid weapons. Duplicate references count once.", MessageType.Info);
        foreach (string warning in table.GetWarnings())
            EditorGUILayout.HelpBox(warning, MessageType.Warning);
    }
}
