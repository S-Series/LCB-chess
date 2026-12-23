using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace LCBChess.EditorTools
{
    /// <summary>
    /// 웹 빌드용 Player Settings를 한 번에 맞추는 메뉴. 메뉴: LCB Chess > Apply Web Release Settings.
    /// 설정은 ProjectSettings.asset을 손으로 고치지 않고 여기서만 바꾼다. 값을 바꾸고 싶으면 이 파일을 고친 뒤 메뉴를 다시 실행한다.
    /// </summary>
    public static class WebBuildSettings
    {
        // 호스팅 서버가 Content-Encoding: br 헤더를 보내 줄 수 있고 HTTPS일 때만 Brotli.
        // 헤더를 못 건드리는 호스팅이면 Gzip으로 바꾸고, 그래도 안 되면 DecompressionFallback을 true로 한다.
        private const WebGLCompressionFormat Compression = WebGLCompressionFormat.Brotli;
        private const bool DecompressionFallback = false;

        // 전투 시뮬레이션과 상태 머신이 잘못된 입력에 예외를 던지므로 None이 아니라 이 값을 쓴다.
        private const WebGLExceptionSupport Exceptions = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

        [MenuItem("LCB Chess/Apply Web Release Settings")]
        public static void Apply()
        {
            NamedBuildTarget target = NamedBuildTarget.WebGL;

            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.stripUnusedMeshComponents = true;
            PlayerSettings.WebGL.compressionFormat = Compression;
            PlayerSettings.WebGL.decompressionFallback = DecompressionFallback;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = Exceptions;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.wasm2023 = true;

            string codeOptimization = TrySetCodeOptimization("DiskSizeLTO");

            // 저장하지 않으면 메모리에만 반영되고 에디터를 닫을 때 사라진다.
            AssetDatabase.SaveAssets();

            Debug.Log(
                "[LCB Chess] 웹 릴리스 설정을 적용하고 저장했습니다:\n"
                + "  il2cppCodeGeneration = " + PlayerSettings.GetIl2CppCodeGeneration(target) + "\n"
                + "  managedStrippingLevel = " + PlayerSettings.GetManagedStrippingLevel(target) + "\n"
                + "  stripEngineCode = " + PlayerSettings.stripEngineCode + "\n"
                + "  stripUnusedMeshComponents = " + PlayerSettings.stripUnusedMeshComponents + "\n"
                + "  compressionFormat = " + PlayerSettings.WebGL.compressionFormat + "\n"
                + "  decompressionFallback = " + PlayerSettings.WebGL.decompressionFallback + "\n"
                + "  dataCaching = " + PlayerSettings.WebGL.dataCaching + "\n"
                + "  exceptionSupport = " + PlayerSettings.WebGL.exceptionSupport + "\n"
                + "  debugSymbolMode = " + PlayerSettings.WebGL.debugSymbolMode + "\n"
                + "  wasm2023 = " + PlayerSettings.WebGL.wasm2023 + "\n"
                + "  codeOptimization = " + codeOptimization + "\n"
                + "  현재 빌드 타깃 = " + EditorUserBuildSettings.activeBuildTarget);

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                Debug.LogWarning("[LCB Chess] 현재 빌드 타깃이 Web이 아닙니다. File > Build Profiles에서 Web으로 전환하세요.");
            }
        }

        // codeOptimization은 Web 빌드 모듈 안에 있어서, 모듈이 없는 PC에서도 이 파일이 컴파일되도록 리플렉션으로 건드린다.
        // 이 값은 Library 폴더에 저장되므로 PC마다 따로 적용해야 한다.
        private static string TrySetCodeOptimization(string valueName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType("UnityEditor.WebGL.UserBuildSettings");
                if (type == null) continue;

                PropertyInfo property = type.GetProperty("codeOptimization", BindingFlags.Public | BindingFlags.Static);
                if (property == null) return "(속성을 찾지 못함)";

                try
                {
                    property.SetValue(null, Enum.Parse(property.PropertyType, valueName));
                    return property.GetValue(null).ToString();
                }
                catch (Exception e)
                {
                    return "(설정 실패: " + e.Message + ")";
                }
            }

            return "(Web 빌드 모듈이 설치되지 않음)";
        }
    }
}
