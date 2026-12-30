using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Makes the scene of Fire Mission 1 from the finished flood map, with the steps that <see cref="EarthquakeSceneBuilder"/> has for
/// every mission on land: opens it, saves it under its own name, takes the flood out, thins what the smoke hides, clears the
/// mission's lots, and stands the row, the crew and the burnt street on the route of <see cref="FireRoute"/>. Building it again
/// gives the same scene. The flood's scene is only ever read.
/// </summary>
public static class FireSceneBuilder
{
    [MenuItem("Bayanihan/Fire/Build Mission 1 Scene")]
    static void BuildMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log("FireSceneBuilder: " + BuildAndSave());
    }

    [MenuItem("Bayanihan/Fire/Build Mission 1 Scene", true)]
    static bool BuildValidate() => !Application.isPlaying;

    /// <summary>Builds the scene and saves it. No dialogs. The answer says what was done, or why nothing was.</summary>
    public static string BuildAndSave()
    {
        FireMissionBuilder.Build();
        var site = EarthquakeSceneBuilder.Begin(FireRoute.Plan, out string why);
        if (site == null) return why;

        EarthquakeSceneBuilder.Drain(site);
        EarthquakeSceneBuilder.Thin(site);
        EarthquakeSceneBuilder.Clear(site);
        EarthquakeSceneBuilder.Kerbs(site);
        EarthquakeSceneBuilder.Mark(site);
        EarthquakeSceneBuilder.AssignMission(FireMissionBuilder.AssetPath);
        if (VehicleImporter.Prefab("FireTruck") == null) VehicleImporter.ImportAll();
        EarthquakeSceneBuilder.Edge(site);
        Physics.SyncTransforms();
        EarthquakeSceneBuilder.Plant(site);
        FireStaging.Stage(site);
        FireHouses.Stand(site);
        FireStaging.Beyond();
        FireStreet.Dress(site);
        EarthquakeSceneBuilder.Settle(site);
        CheckWater(site);
        return EarthquakeSceneBuilder.Finish(site);
    }

    /// <summary>Everything that needs water has to be in reach from the one good place to park, and so has the hydrant.</summary>
    static void CheckWater(EarthquakeSceneBuilder.Site site)
    {
        Vector2 park = site.Flat(FireRoute.Places["Best_Parking"]);
        float hydrant = Vector2.Distance(park, site.Flat(FireRoute.Places["Hydrant"]));
        if (hydrant > 7.5f) site.notes.Add("!! the hydrant is " + hydrant.ToString("0.0") + " m from the best parking");
        foreach (var t in Object.FindObjectsByType<WetTarget>(FindObjectsSortMode.None))
        {
            Vector3 aim = t.AimFrom(site.On(park));
            float away = Vector2.Distance(park, new Vector2(aim.x, aim.z));
            if (away > FireRoute.WaterWithin) site.notes.Add("!! " + t.name + " is " + away.ToString("0.0") + " m from the best parking");
        }
    }
}
