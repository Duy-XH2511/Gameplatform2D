using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LevelTransition
{
    private static bool loading;
    private static string destination;
    private static int health;
    private static int maximumHealth;
    private static Weapon carriedWeapon;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SceneManager.sceneLoaded -= Arrived;
        loading = false;
        destination = null;
        carriedWeapon = null;
    }

    public static bool TryLoad(Player player, string scene)
    {
        if (loading || player == null || !player.enabled || player.Health.IsDead) return false;
        if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError("Cannot enter level: add the saved destination scene to Build Settings. Scene: " + scene);
            return false;
        }

        health = player.Health.CurrentHealth;
        maximumHealth = player.Health.MaxHealth;
        carriedWeapon = player.EquippedWeapon;
        destination = scene;
        loading = true;
        SceneManager.sceneLoaded += Arrived;
        try
        {
            if (carriedWeapon != null)
            {
                player.UnequipWeapon();
                UnityEngine.Object.DontDestroyOnLoad(carriedWeapon.gameObject);
            }
            // Pause combat while the destination loads so entry health cannot change mid-transfer.
            Time.timeScale = 0f;
            SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            return true;
        }
        catch (Exception error)
        {
            var weapon = carriedWeapon;
            Reset();
            if (weapon != null)
            {
                SceneManager.MoveGameObjectToScene(weapon.gameObject, player.gameObject.scene);
                player.EquipWeapon(weapon);
            }
            Time.timeScale = 1f;
            Debug.LogException(error);
            return false;
        }
    }

    private static void Arrived(Scene scene, LoadSceneMode mode)
    {
        if (!loading || (scene.path != destination && scene.name != destination)) return;
        var weapon = carriedWeapon;
        try
        {
            var player = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Player>()).FirstOrDefault();
            if (player == null) throw new InvalidOperationException("Destination level has no playable Player.");
            if (weapon != null) SceneManager.MoveGameObjectToScene(weapon.gameObject, scene);
            player.RestoreProgress(health, maximumHealth, weapon);
            weapon = null;
        }
        catch (Exception error)
        {
            if (weapon != null) UnityEngine.Object.Destroy(weapon.gameObject);
            Debug.LogException(error);
        }
        finally
        {
            Reset();
            Time.timeScale = 1f;
        }
    }
}
