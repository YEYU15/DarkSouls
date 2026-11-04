//  Copyright (c) 2025-present amlovey
//  
using System;
using OmniShader.Common;
using UnityEditor;

namespace OmniShader.Editor
{
    public class OnLoad : AssetPostprocessor
    {
        // 插件修复新增：脚本域重载后，等待资源导入完成再查找样式和解包，避免得到空路径。
        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths, bool didDomainReload)
        {
            if (didDomainReload)
            {
                Init();
            }
        }

        static void Init()
        {
            try
            {
                OmniShaderMetaDataGenerator.Generate();
                
                if (Unpacker.UnpackInNeeds(Constants.OS_VERSION))
                {
                    Communicator.TryEnsureExecuableIfNeeds();
                }
            }
            catch(Exception e)
            {
                UnityEngine.Debug.LogException(e);
            }
        }
    }
}
