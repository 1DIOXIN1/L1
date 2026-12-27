using UnityEngine;
using UnityEditor;
using System;
public class S07Import : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/_Project/Art/Models/Environment/School/S07_")) return;
        var m = (ModelImporter) assetImporter;
        m.globalScale=1; m.useFileScale=true;
        m.importAnimation=false;
        m.animationType=ModelImporterAnimationType.None;
        m.materialImportMode=ModelImporterMaterialImportMode.None;
        m.importCameras=false; m.importLights=false;
        m.isReadable=false; m.weldVertices=true;
        m.importNormals=ModelImporterNormals.Import;
        m.importTangents=ModelImporterTangents.CalculateMikk;
        m.meshCompression=ModelImporterMeshCompression.Off;
        m.generateSecondaryUV=assetPath.EndsWith("_Shell.fbx")||assetPath.EndsWith("_Fit.fbx");
        m.secondaryUVAngleDistortion=8; m.secondaryUVAreaDistortion=15;
        m.secondaryUVHardAngle=70;
        m.secondaryUVPackMargin=4f;
        m.swapUVChannels=false;
        m.addCollider=false;
    }
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith("Assets/_Project/Art/Textures/School/"))return;
        var t=(TextureImporter)assetImporter;
        bool paper=assetPath.Contains("/Print") || assetPath.Contains("/Art_") || assetPath.Contains("/Holo_");
        t.maxTextureSize=2048; t.sRGBTexture=!assetPath.Contains("_NR.");
        t.mipmapEnabled=true; t.filterMode=FilterMode.Trilinear; t.anisoLevel=8;
        t.wrapMode=paper?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
        t.textureCompression=TextureImporterCompression.CompressedHQ;
        t.alphaIsTransparency=paper;
    }
}
