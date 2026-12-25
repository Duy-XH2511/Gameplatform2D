using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class BossFlowVerification
{
    const string Pending="BossFlowVerification.Pending";
    static double started;
    static BossFlowVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending,false)) return;
            SessionState.SetBool(Pending,false);
            Time.captureDeltaTime=1f/60f;
            started=EditorApplication.timeSinceStartup;
            EditorApplication.update+=Pump;
            var driver=new GameObject("Boss Flow Verification").AddComponent<CombatVerificationDriver>();
            Object.DontDestroyOnLoad(driver.gameObject);
            driver.Run(Verify(),(code,message)=>
            {
                Time.timeScale=1;
                File.AppendAllText("combat-verification-results.txt",message+"\n");
                EditorApplication.Exit(code);
            });
        };
    }
    static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup-started>150)
        {
            File.AppendAllText("combat-verification-results.txt","FAIL: boss flow timed out.\n");
            EditorApplication.Exit(1);
        }
    }
    public static void Run()
    {
        File.WriteAllText("combat-verification-results.txt","");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Pending,true);
        PlayerSettings.runInBackground=true;
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }
    static void Check(bool condition,string message)
    {
        if(!condition) throw new Exception(message);
        File.AppendAllText("combat-verification-results.txt","PASS: "+message+"\n");
    }
    static void Set(object target,string name,object value)
    {
        var field=target.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance);
        if(field!=null) field.SetValue(target,value);
    }
    static IEnumerator Verify()
    {
        var player=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Player/BlueWizard Animations/BlueWizard/2BlueWizardIdle/Player.prefab")).GetComponent<Player>();
        player.GetComponent<Rigidbody2D>().simulated=false;
        var root=new GameObject("Melee Contract",typeof(SpriteRenderer),typeof(BoxCollider2D),typeof(Rigidbody2D),typeof(Animator));
        root.SetActive(false);
        root.transform.position=Vector3.up;
        root.GetComponent<BoxCollider2D>().size=new Vector2(4.8f,5.2f);
        root.GetComponent<BoxCollider2D>().offset=new Vector2(0,2.6f);
        root.GetComponent<Rigidbody2D>().simulated=false;
        var probe=new GameObject("Ground Probe").transform;
        probe.SetParent(root.transform,false);
        probe.localPosition=new Vector3(2.5f,.1f,0);
        var floor=new GameObject("Contract Floor",typeof(BoxCollider2D));
        floor.layer=6;
        floor.transform.position=new Vector3(15,.5f,0);
        floor.GetComponent<BoxCollider2D>().size=new Vector2(40,1);
        var enemy=root.AddComponent<Enemy>();
        Set(enemy,"groundCheck",probe);
        Set(enemy,"groundLayer",(LayerMask)(1<<6));
        Set(enemy,"attackRange",4f);
        Set(enemy,"attackVerticalTolerance",0f);
        Set(enemy,"attackBoxSize",new Vector2(6f,1.3f));
        Set(enemy,"attackBoxOffset",new Vector2(3.5f,.65f));
        Set(enemy,"spriteFacesLeft",true);
        Set(enemy,"movementBounds",new Vector2(11,19));
        Set(enemy,"hitStunDuration",0f);
        root.SetActive(true);
        yield return null;
        enemy.enabled=false;
        enemy.Flip(-1);
        player.transform.position=new Vector3(-4,1.6f,0);
        Physics2D.SyncTransforms();
        int health=player.Health.CurrentHealth;
        enemy.TryAttackHit();
        Check(player.Health.CurrentHealth==health-1,"Boss forward ground cleave damages the player.");
        health=player.Health.CurrentHealth;
        player.transform.position=new Vector3(-4,4.6f,0);
        Physics2D.SyncTransforms();
        enemy.TryAttackHit();
        Check(player.Health.CurrentHealth==health,"Standing above the cleave avoids damage even beside the boss's tall body.");
        player.transform.position=new Vector3(4,1.6f,0);
        Physics2D.SyncTransforms();
        enemy.TryAttackHit();
        Check(player.Health.CurrentHealth==health,"Cleave cannot damage a player behind the locked facing.");
        enemy.Flip(1);
        enemy.TryAttackHit();
        Check(player.Health.CurrentHealth==health-1,"Mirrored cleave damages the player on the opposite side.");
        enemy.Flip(-1);
        Check(!enemy.Sr.flipX,"Left-facing source art agrees with the boss's gameplay facing.");
        enemy.StateMachine.ChangeState(enemy.AttackState);
        enemy.TakeDamage(1);
        Check(enemy.StateMachine.CurrentState==enemy.AttackState,"Boss damage does not cancel every windup into permanent hit stun.");
        root.transform.position=new Vector3(11,1,0);
        enemy.Rb.position=new Vector2(11,1);
        Physics2D.SyncTransforms();
        Check(!enemy.CanMoveInDirection(-1) && enemy.CanMoveInDirection(1),"Boss turns at the arena patrol boundary while retaining inward movement.");
        Object.Destroy(floor);
        Object.Destroy(root);
        Object.Destroy(player.gameObject);
        yield return null;
        SceneManager.LoadScene("New map");
        yield return null;
        yield return null;
        var flow=VerifyFromMap(Object.FindAnyObjectByType<Player>());
        while(flow.MoveNext()) yield return flow.Current;
    }

    public static IEnumerator VerifyFromMap(Player player)
    {
        foreach(var enemy in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        { enemy.enabled=false; enemy.Rb.simulated=false; }
        var weapon=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Weapons/BookGreen/Prefabs/BookGreen.prefab")).GetComponent<Weapon>();
        Check(player.EquipWeapon(weapon),"Player can bring a looted weapon to the boss gate.");
        int weaponId=weapon.GetInstanceID();
        // The forest starts with one HP. Use a wounded survivor to exercise both values.
        player.Health.Restore(5, 5);
        player.Health.TakeDamage(2);
        Check(player.Health.CurrentHealth==3 && player.Health.MaxHealth==5,"The player reaches the gate wounded but alive.");
        int health=player.Health.CurrentHealth,maximum=player.Health.MaxHealth;
        var finish=GameObject.Find("Finish Sign");
        player.transform.position=finish.GetComponent<Collider2D>().bounds.center;
        Physics2D.SyncTransforms();
        finish.SendMessage("OnTriggerEnter2D",player.GetComponent<Collider2D>());
        finish.SendMessage("OnTriggerEnter2D",player.GetComponent<Collider2D>());
        float until=Time.realtimeSinceStartup+15;
        while(SceneManager.GetActiveScene().name!="BossArena" && Time.realtimeSinceStartup<until) yield return null;
        Check(SceneManager.GetActiveScene().name=="BossArena","Forest gate loads BossArena instead of declaring victory.");
        yield return null;
        yield return null;
        player=Object.FindAnyObjectByType<Player>();
        Check(player.Health.CurrentHealth==health && player.Health.MaxHealth==maximum,"Scene transfer preserves current and maximum health.");
        Check(player.HasWeapon && player.EquippedWeapon.GetInstanceID()==weaponId,"Scene transfer preserves the exact equipped weapon instance.");
        Check(player.EquippedWeapon.gameObject.scene==player.gameObject.scene,"Carried weapon belongs to the destination scene and will not leak into another run.");
        Check(Object.FindObjectsByType<Player>(FindObjectsSortMode.None).Length==1 && Time.timeScale==1,"Repeated gate triggers create one living player and resume time.");
        var boss=Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None).Single();
        Check(boss.Health.MaxHealth>=50 && boss.GetComponent<EnemyHealthBar>().Kind==EnemyHealthBarKind.Boss,"Arena contains a real combat boss with a boss health bar.");
        boss.enabled=false;
        // Keep the boss stationary without removing its collider from projectile queries.
        boss.Rb.constraints = RigidbodyConstraints2D.FreezeAll;
        Vector3 cameraPosition=Camera.main.transform.position;
        player.transform.position=new Vector3(3.2f,1.65f,0);
        player.Rb.linearVelocity=Vector2.zero;
        for(int i=0;i<25;i++) yield return new WaitForFixedUpdate();
        player.Rb.linearVelocity=new Vector2(0,10);
        bool landed=false;
        for(int i=0;i<150;i++)
        {
            yield return new WaitForFixedUpdate();
            if(player.Rb.linearVelocity.y<=.1f && Mathf.Abs(player.GetComponent<Collider2D>().bounds.min.y-2.5f)<.09f)
            { landed=true; break; }
        }
        Check(landed,"Actual player physics jumps through a one-way platform and lands on its top.");
        Check(Vector3.Distance(Camera.main.transform.position,cameraPosition)<.01f,"Boss arena camera stays fixed while the player moves and jumps.");
        player.transform.position=new Vector3(boss.transform.position.x-4f,1.65f,0);
        player.Rb.linearVelocity=Vector2.zero;
        player.Rb.simulated=false;
        player.Flip(1);
        int bossHp=boss.Health.CurrentHealth;
        Check(player.TryUseSkill(0),"Transferred weapon can still cast in the arena.");
        for(int i=0;i<180 && boss.Health.CurrentHealth==bossHp;i++) yield return null;
        Check(boss.Health.CurrentHealth<bossHp,"The carried weapon's real attack damages the boss.");
        boss.TakeDamage(99999);
        yield return null;
        Check(boss.Health.IsDead && boss.Animator.GetCurrentAnimatorStateInfo(0).IsName("Enemy_Death"),"Defeating the boss starts its death animation.");
        until=Time.realtimeSinceStartup+10;
        while(Time.timeScale!=0 && Time.realtimeSinceStartup<until) yield return null;
        Check(Time.timeScale==0 && Button("VictoryPlayAgain").gameObject.activeInHierarchy,"Boss death completes the level after its death animation.");
        player.Health.TakeDamage(999);
        yield return null;
        Check(Button("VictoryPlayAgain").gameObject.activeInHierarchy && !Button("Playagain").gameObject.activeInHierarchy,"Late damage cannot replace victory with Game Over.");
        var handle=SceneManager.GetActiveScene().handle;
        Button("VictoryPlayAgain").onClick.Invoke();
        while(SceneManager.GetActiveScene().handle==handle) yield return null;
        yield return null;
        yield return null;
        player=Object.FindAnyObjectByType<Player>();
        Check(player.Health.CurrentHealth==player.Health.MaxHealth && player.HasWeapon && Time.timeScale==1,"Replay starts a fresh boss attempt without stale transferred health or weapons.");
        player.Health.TakeDamage(999);
        yield return null;
        Check(Button("Playagain").gameObject.activeInHierarchy && Time.timeScale==0,"Boss arena death shows a working Game Over screen.");
        Button("Exit").onClick.Invoke();
        while(SceneManager.GetActiveScene().name!="Menu") yield return null;
        yield return null;
        Object.FindAnyObjectByType<MainMenu>().PlayGame();
        yield return null;
        yield return null;
        player=Object.FindAnyObjectByType<Player>();
        Check(SceneManager.GetActiveScene().name=="New map" && player.Health.CurrentHealth==player.Health.MaxHealth && player.HasWeapon,"A new run from Menu starts clean after the boss encounter.");
    }
    static Button Button(string name)=>Object.FindObjectsByType<Button>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(b=>b.name==name);
}
