using NUnit.Framework;
using UnityEditor.SceneManagement;

/// <summary>Both Mabuhay maps can be driven from end to end: no hole, nothing on or through a road, no part missing (<see cref="MapCheck"/>).</summary>
public class MapCheckTests
{
    [TestCase("Assets/Scenes/Maps/MabuhayGameplay.unity")]
    [TestCase("Assets/Scenes/Maps/MabuhayEarthquake.unity")]
    public void The_map_has_no_faults(string path)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var faults = MapCheck.Run(scene);
            Assert.IsNotNull(faults, "no map in " + path);
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }
}
