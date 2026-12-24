using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the Category and Mission catalogue in Assets/Resources/MissionSelect: Flood, Earthquake and Fire (in that
/// order), two missions each. Flood Mission 1 opens the flood rescue and Earthquake Mission 1 the earthquake one (both through
/// the Loadout); the rest are blank placeholders until they are made. Re-running it keeps the assets' GUIDs and overwrites their values.
/// </summary>
public static class MissionCatalogueBuilder
{
    const string Folder = "Assets/Resources/" + DisasterCategory.ResourceFolder;
    const string Art = "Assets/UI/Figma/Category/";

    [MenuItem("Bayanihan/Missions/Build Mission Catalogue")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", DisasterCategory.ResourceFolder);

        var flood1 = Mission("flood_1", "MISSION 1", "mission_flood_1", SceneFlow.Loadout);
        var flood2 = Mission("flood_2", "MISSION 2", "mission_flood_2", "");
        Category("flood", "FLOOD", "cat_flood", 0, flood1, flood2);
        Category("earthquake", "EARTHQUAKE", "cat_earthquake", 1,
                 Mission("earthquake_1", "MISSION 1", null, SceneFlow.Loadout, MapChoice.QuakeId), Mission("earthquake_2", "MISSION 2", null, ""));
        Category("fire", "FIRE", "cat_fire", 2,
                 Mission("fire_1", "MISSION 1", null, ""), Mission("fire_2", "MISSION 2", null, ""));
        AssetDatabase.SaveAssets();
        Debug.Log("MissionCatalogueBuilder: built " + Folder);
    }

    static T Asset<T>(string file) where T : ScriptableObject
    {
        string path = Folder + "/" + file + ".asset";
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
        return a;
    }

    static MissionEntry Mission(string id, string name, string image, string scene, string mapId = "")
    {
        var m = Asset<MissionEntry>("Mission_" + id);
        m.id = id;
        m.displayName = name;
        m.image = image != null ? AssetDatabase.LoadAssetAtPath<Sprite>(Art + image + ".png") : null;
        m.scene = scene;
        m.mapId = mapId;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Category(string id, string name, string image, int order, params MissionEntry[] missions)
    {
        var c = Asset<DisasterCategory>("Category_" + id);
        c.id = id;
        c.displayName = name;
        c.image = AssetDatabase.LoadAssetAtPath<Sprite>(Art + image + ".png");
        c.order = order;
        c.missions = missions;
        EditorUtility.SetDirty(c);
    }
}
