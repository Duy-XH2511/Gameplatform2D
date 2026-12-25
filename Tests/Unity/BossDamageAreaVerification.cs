using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class BossDamageAreaVerification
{
    const string Result="damage-area-results.txt";
    static Bounds BoundsOf(Enemy enemy)=>(Bounds)typeof(Enemy).GetMethod("GetAttackBounds",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(enemy,null);
    static void Check(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
        File.AppendAllText(Result,"PASS: "+message+"\n");
    }
    static void Box(Enemy enemy,Vector2 size,Vector2 offset)
    {
        var data=new SerializedObject(enemy);
        data.FindProperty("attackBoxSize").vector2Value=size;
        data.FindProperty("attackBoxOffset").vector2Value=offset;
        data.FindProperty("spriteFacesLeft").boolValue=true;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    public static void Run()
    {
        File.WriteAllText(Result,"");
        var scene=EditorSceneManager.NewPreviewScene();
        Editor editor=null;
        int code=1;
        try
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Enemy/DemonSlime/DemonSlime.prefab");
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            var enemy=obj.GetComponent<Enemy>();
            obj.transform.position=new Vector3(3,1,0);
            obj.transform.localScale=Vector3.one;
            var renderer=obj.GetComponent<SpriteRenderer>();
            renderer.flipX=false;
            Box(enemy,new Vector2(2,2.5f),new Vector2(1.5f,1.25f));
            var bounds=BoundsOf(enemy);
            Check(Mathf.Abs(bounds.size.x-2)<.001f&&Mathf.Abs(bounds.size.y-2.5f)<.001f,
                "Editing the directional box updates the real damage dimensions immediately.");
            Check(Mathf.Abs(bounds.center.x-1.5f)<.001f&&Mathf.Abs(bounds.center.y-2.25f)<.001f,
                "Edit-mode damage preview follows left-facing boss artwork instead of defaulting to the right.");
            renderer.flipX=true;
            bounds=BoundsOf(enemy);
            Check(Mathf.Abs(bounds.center.x-4.5f)<.001f,"Flipping the artwork mirrors the edit-mode damage preview.");
            editor=Editor.CreateEditor(enemy);
            Check(editor.GetType().Name=="EnemyEditor","Enemy uses the damage-area inspector.");
            var apply=editor.GetType().GetMethod("ApplyBounds",BindingFlags.NonPublic|BindingFlags.Instance);
            Check(apply!=null,"Scene editing applies the same serialized damage box used at runtime.");
            // Undo reconstructs the instance from its prefab and recorded overrides.
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(enemy);
            Undo.IncrementCurrentGroup();
            var before=BoundsOf(enemy);
            var desired=new Bounds(new Vector3(5,2.5f,0),new Vector3(4,3,0));
            apply.Invoke(editor,new object[]{enemy,desired});
            Undo.FlushUndoRecordObjects();
            bounds=BoundsOf(enemy);
            Check(Vector3.Distance(bounds.center,desired.center)<.001f&&Vector3.Distance(bounds.size,desired.size)<.001f,
                "Dragging the Scene handle changes the effective damage bounds.");
            Undo.PerformUndo();
            bounds=BoundsOf(enemy);
            Check(Vector3.Distance(bounds.center,before.center)<.001f&&Vector3.Distance(bounds.size,before.size)<.001f,
                "Undo restores the prior damage size and offset. Before: "+before+" After: "+bounds);
            Box(enemy,Vector2.zero,Vector2.zero);
            var data=new SerializedObject(enemy);
            data.FindProperty("attackRange").floatValue=1;
            data.FindProperty("attackVerticalTolerance").floatValue=.5f;
            data.ApplyModifiedPropertiesWithoutUndo();
            obj.GetComponent<BoxCollider2D>().size=new Vector2(4,5);
            Physics2D.SyncTransforms();
            bounds=BoundsOf(enemy);
            Check(Mathf.Abs(bounds.size.x-6)<.001f&&Mathf.Abs(bounds.size.y-6)<.001f,
                "Normal enemies retain their existing range-based damage calculation.");
            File.AppendAllText(Result,"PASS: all damage-area editor checks.\n");
            code=0;
        }
        catch(Exception error){File.AppendAllText(Result,"FAIL: "+error+"\n");}
        finally
        {
            if(editor!=null)Object.DestroyImmediate(editor);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        EditorApplication.Exit(code);
    }
}
