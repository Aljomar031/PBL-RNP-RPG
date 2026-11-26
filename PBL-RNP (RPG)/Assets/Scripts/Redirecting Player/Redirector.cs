using UnityEngine;
using UnityEngine.SceneManagement;

public class Redirector : MonoBehaviour
{
    [SerializeField] private string sceneToLoad;
    [SerializeField] private string spawnPointName;
    [SerializeField] private string playerTag = "Player";

    private static string nextSpawnPointName;
    private bool isLoading;

    // When the Player enters this trigger, remember the arrival point
    // and load the destination scene.
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isLoading || !other.CompareTag(playerTag))
            return;

        isLoading = true;
        LoadSceneAtSpawnPoint(sceneToLoad, spawnPointName);
    }

    // The Player uses this after the destination scene loads.
    public static string TakeSpawnPointName()
    {
        string result = nextSpawnPointName;
        nextSpawnPointName = null;
        return result;
    }

    // Lets an interactable door use the same scene and spawn-point transition as a doorway trigger.
    public static void LoadSceneAtSpawnPoint(string sceneName, string arrivalSpawnPoint)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning("Cannot load a scene because its name is empty.");
            return;
        }

        nextSpawnPointName = arrivalSpawnPoint;
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.CapturePartyProgress();

        Time.timeScale = 1f;
        CharacterController.ResetMovementLocksForSceneChange();
        SceneManager.LoadScene(sceneName);
    }

    // Keeps the existing method available for any Inspector button
    // that already calls it.
    public void GoToScene(string sceneName)
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.CapturePartyProgress();

        Time.timeScale = 1f;
        CharacterController.ResetMovementLocksForSceneChange();
        SceneManager.LoadScene(sceneName);
    }
}
