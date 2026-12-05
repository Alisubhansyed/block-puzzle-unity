using UnityEngine;

/// <summary>Spawns the game automatically when any scene loads, so no scene setup is needed.</summary>
public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (Object.FindAnyObjectByType<BlockPuzzleGame>() != null) return;
        new GameObject("Game").AddComponent<BlockPuzzleGame>();
    }
}
