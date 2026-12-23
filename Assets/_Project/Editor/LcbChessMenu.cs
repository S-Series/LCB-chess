using System.Collections.Generic;
using System.IO;
using LCBChess.Core.Data;
using LCBChess.Game;
using LCBChess.Game.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LCBChess.EditorTools
{
    /// <summary>
    /// 메뉴 LCB Chess 아래의 설정 도구.
    /// - Set Up Game Scene: 지금 열린 씬에 게임을 돌리는 오브젝트를 만든다.
    /// - Create Default Content Assets: 코드에 들어 있는 기본 콘텐츠를 인스펙터에서 고칠 수 있는 에셋으로 뽑는다.
    /// </summary>
    public static class LcbChessMenu
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string DatabasePath = DataRoot + "/ContentDatabase.asset";

        [MenuItem("LCB Chess/Set Up Game Scene", priority = 0)]
        public static void SetUpGameScene()
        {
            GameFlowController flow = Object.FindAnyObjectByType<GameFlowController>();
            if (flow == null)
            {
                var gameObject = new GameObject("Game");
                Undo.RegisterCreatedObjectUndo(gameObject, "Set Up Game Scene");
                flow = gameObject.AddComponent<GameFlowController>();
            }

            var database = AssetDatabase.LoadAssetAtPath<ContentDatabase>(DatabasePath);
            if (database != null)
            {
                var serialized = new SerializedObject(flow);
                serialized.FindProperty("database").objectReferenceValue = database;
                serialized.ApplyModifiedProperties();
            }

            if (Camera.main == null)
            {
                var cameraObject = new GameObject("Main Camera");
                Undo.RegisterCreatedObjectUndo(cameraObject, "Set Up Game Scene");
                cameraObject.tag = "MainCamera";
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 8f;
                cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            }

            EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);
            Selection.activeGameObject = flow.gameObject;

            string message = "씬에 Game 오브젝트를 준비했습니다. Play를 누르면 런이 시작됩니다.";
            if (database == null) message += "\n\n데이터 에셋이 없어서 코드에 들어 있는 기본 콘텐츠로 돕니다. 수치를 인스펙터에서 고치려면 LCB Chess > Create Default Content Assets를 먼저 실행하세요.";
            if (Shader.Find("TextMeshPro/Distance Field") == null)
                message += "\n\nTextMeshPro 기본 리소스가 아직 없습니다. Window > TextMeshPro > Import TMP Essential Resources를 한 번 실행하세요. 안 하면 글자가 나오지 않습니다.";
            EditorUtility.DisplayDialog("LCB Chess", message, "확인");
        }

        [MenuItem("LCB Chess/Create Default Content Assets", priority = 1)]
        public static void CreateDefaultContentAssets()
        {
            if (File.Exists(DatabasePath) && !EditorUtility.DisplayDialog("LCB Chess",
                    "데이터 에셋이 이미 있습니다. 기본값으로 덮어쓸까요? 인스펙터에서 고친 수치가 사라집니다.", "덮어쓰기", "취소"))
            {
                return;
            }

            EnsureFolder(DataRoot, "Config");
            EnsureFolder(DataRoot, "Units");
            EnsureFolder(DataRoot, "Synergies");
            EnsureFolder(DataRoot, "Encounters");

            GameContent content = DefaultContent.Create();

            GameConfig config = LoadOrCreate<GameConfig>(DataRoot + "/Config/GameConfig.asset");
            config.rules = content.Rules;
            config.economy = content.Economy;
            config.run = content.Run;
            EditorUtility.SetDirty(config);

            var units = new List<UnitDefinition>();
            for (int i = 0; i < content.Units.Count; i++)
            {
                UnitData data = content.Units[i];
                UnitDefinition asset = LoadOrCreate<UnitDefinition>(DataRoot + "/Units/Unit_" + data.id + ".asset");
                asset.data = data;
                asset.color = VisualDefaults.UnitColor(data);
                EditorUtility.SetDirty(asset);
                units.Add(asset);
            }

            var synergies = new List<SynergyDefinition>();
            for (int i = 0; i < content.Synergies.Count; i++)
            {
                SynergyData data = content.Synergies[i];
                SynergyDefinition asset = LoadOrCreate<SynergyDefinition>(DataRoot + "/Synergies/Synergy_" + data.id + ".asset");
                asset.data = data;
                asset.color = VisualDefaults.SynergyColor(data.id);
                EditorUtility.SetDirty(asset);
                synergies.Add(asset);
            }

            var encounters = new List<EncounterDefinition>();
            for (int i = 0; i < content.Encounters.Count; i++)
            {
                EncounterData data = content.Encounters[i];
                EncounterDefinition asset = LoadOrCreate<EncounterDefinition>(DataRoot + "/Encounters/Encounter_" + data.id + ".asset");
                asset.data = data;
                EditorUtility.SetDirty(asset);
                encounters.Add(asset);
            }

            ContentDatabase database = LoadOrCreate<ContentDatabase>(DatabasePath);
            database.config = config;
            database.units = units;
            database.synergies = synergies;
            database.encounters = encounters;
            EditorUtility.SetDirty(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 씬에 이미 Game 오브젝트가 있으면 바로 연결해 준다.
            GameFlowController flow = Object.FindAnyObjectByType<GameFlowController>();
            if (flow != null)
            {
                var serialized = new SerializedObject(flow);
                serialized.FindProperty("database").objectReferenceValue = database;
                serialized.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);
            }

            Selection.activeObject = database;
            Debug.Log("[LCB Chess] 기본 콘텐츠 에셋을 만들었습니다: 유닛 " + units.Count + ", 시너지 " + synergies.Count + ", 적 편성 " + encounters.Count + ". 위치: " + DataRoot);
        }

        [MenuItem("LCB Chess/Validate Content", priority = 2)]
        public static void ValidateContent()
        {
            var database = AssetDatabase.LoadAssetAtPath<ContentDatabase>(DatabasePath);
            GameContent content = database != null ? database.BuildContent() : DefaultContent.Create();
            List<string> problems = content.Validate();

            if (problems.Count == 0)
            {
                Debug.Log("[LCB Chess] 데이터에 문제가 없습니다. (" + (database != null ? "에셋" : "코드 기본값") + " 기준)");
                return;
            }
            for (int i = 0; i < problems.Count; i++) Debug.LogWarning("[LCB Chess] 데이터 문제: " + problems[i]);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
