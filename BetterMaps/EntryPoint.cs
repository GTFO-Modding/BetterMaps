using AIGraph;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using CellMenu;
using GTFO.API;
using HarmonyLib;
using LevelGeneration;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace BetterMaps;
[BepInPlugin("BetterMaps", "BetterMaps", VersionInfo.Version)]
[BepInDependency("dev.gtfomodding.gtfo-api", BepInDependency.DependencyFlags.HardDependency)]
internal class EntryPoint : BasePlugin
{
    private Harmony _Harmony = null;

    private ConfigEntry<float> _BlurFactor;
    private ConfigEntry<float> _OutlineFactor;

    private ConfigEntry<int> _RO_Door;
    private ConfigEntry<int> _RO_ResourceLocker;
    private ConfigEntry<int> _RO_ResourceBox;
    private ConfigEntry<int> _RO_Terminal;
    private ConfigEntry<int> _RO_Ladder;
    private ConfigEntry<int> _RO_Sign;
    private ConfigEntry<int> _RO_DisinfectionStn;
    private ConfigEntry<int> _RO_Generator;
    private ConfigEntry<int> _RO_BulkheadDC;

    private const string CAT_QUALITY = "Map Quality";
    private const string CAT_ORDER = "Map Icon Sorting Order";

    private const int NORMAL = 0;
    private const int HIGH = 1;
    private const int HIGHEST = 2;

    public override void Load()
    {
        _BlurFactor = Config.Bind(CAT_QUALITY, "Blur Scale", 0.15f);
        _OutlineFactor = Config.Bind(CAT_QUALITY, "Outline Scale", 0.05f);

        _RO_Door = Config.Bind(CAT_ORDER, "Door", HIGH);
        _RO_ResourceLocker = Config.Bind(CAT_ORDER, "Resource Locker", HIGHEST);
        _RO_ResourceBox = Config.Bind(CAT_ORDER, "Resource Box", HIGHEST);
        _RO_Terminal = Config.Bind(CAT_ORDER, "Terminal", HIGHEST);
        _RO_Ladder = Config.Bind(CAT_ORDER, "Ladder", NORMAL);
        _RO_Sign = Config.Bind(CAT_ORDER, "Sign", NORMAL);
        _RO_DisinfectionStn = Config.Bind(CAT_ORDER, "Disinfection Station", HIGHEST);
        _RO_Generator = Config.Bind(CAT_ORDER, "Generator", HIGHEST);
        _RO_BulkheadDC = Config.Bind(CAT_ORDER, "Bulkhead DC", HIGHEST);

        _Harmony = new Harmony($"{VersionInfo.RootNamespace}.Harmony");
        _Harmony.PatchAll();
        Logger.Info($"Plugin has loaded with {_Harmony.GetPatchedMethods().Count()} patches!");
        LevelAPI.OnBuildDone += OnBuildDone;
        AssetAPI.OnImplReady += OnGameLoaded;
    }

    private void OnGameLoaded()
    {
        var zonePrefab = GuiManager.MainMenuLayer.PageMap.m_zoneGUIPrefab;
        var areaPrefab = zonePrefab.GetComponentInChildren<CM_MapZoneGUIItem>().m_areaGUIPrefab;
        var areaItem = areaPrefab.GetComponentInChildren<CM_MapAreaGUIItem>();

        ApplySortingOrder(areaItem.m_doorGUIPrefab, _RO_Door.Value);
        ApplySortingOrder(areaItem.m_resourceLockerGUIPrefab, _RO_ResourceLocker.Value);
        ApplySortingOrder(areaItem.m_resourceBoxGUIPrefab, _RO_ResourceBox.Value);
        ApplySortingOrder(areaItem.m_computerTerminalGUIPrefab, _RO_Terminal.Value);
        ApplySortingOrder(areaItem.m_ladderGUIPrefab, _RO_Ladder.Value);
        ApplySortingOrder(areaItem.m_signGUIPrefab, _RO_Sign.Value);
        ApplySortingOrder(areaItem.m_disinfectionStationGUIPrefab, _RO_DisinfectionStn.Value);
        ApplySortingOrder(areaItem.m_powerGeneratorGUIPrefab, _RO_Generator.Value);
        ApplySortingOrder(areaItem.m_bulkheadDoorControllerGUIPrefab, _RO_BulkheadDC.Value);
    }

    private void ApplySortingOrder(GameObject prefab, int order)
    {
        var spriteRenderers = prefab.GetComponentsInChildren<SpriteRenderer>(includeInactive: true);
        foreach (var spriteRenderer in spriteRenderers)
        {
            spriteRenderer.sortingOrder = order;
        }

        var tmps = prefab.GetComponentsInChildren<TextMeshPro>(includeInactive: true);
        foreach (var tmp in tmps)
        {
            tmp.sortingOrder = order;
        }
    }

    private void OnBuildDone()
    {
        var mapDetails = MapDetails.Current;
        mapDetails.m_mapResolution = Mathf.Min(mapDetails.m_mapResolution, mapDetails.m_mapRenderResolution);
        mapDetails.m_navmesh = CreateNavMesh(flipMesh: true);
        mapDetails.SetupMeshRendering();
        mapDetails.m_bounds = mapDetails.m_mapMeshRenderer.bounds;
        mapDetails.m_bounds.Expand(new Vector3(64f, 0f, 64f));
        mapDetails.s_boundsCenter = mapDetails.m_bounds.center;
        mapDetails.s_boundsExtentsX = mapDetails.m_bounds.extents.x;
        mapDetails.s_boundsExtentsZ = mapDetails.m_bounds.extents.z;
        DrawMapBasis(mapDetails);
    }

    private void DrawMapBasis(MapDetails md)
    {
        int num = (int)md.m_bounds.size.x * md.m_mapRenderResolution;
        int num2 = (int)md.m_bounds.size.z * md.m_mapRenderResolution;
        md.GetClampedRes(1024, ref num, ref num2, out _, out _, out var downscale);
        float factor = 0.005f * downscale;
        float blurFactor = factor * _BlurFactor.Value;
        float outlineFactor = factor * _OutlineFactor.Value;
        int num6 = Shader.PropertyToID("_SamplingScale");
        md.m_findMapOutline_Material.SetFloat(num6, outlineFactor);
        md.m_SDF_Material.SetFloat(num6, outlineFactor);
        md.m_blurX.SetFloat(num6, blurFactor);
        md.m_blurY.SetFloat(num6, blurFactor);
        RenderTexture rtTemp1 = new RenderTexture(num, num2, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        RenderTexture rtTemp2 = new RenderTexture(num, num2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        RenderTexture rtTemp3 = new RenderTexture(md.m_mapTexture.width, md.m_mapTexture.height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        rtTemp1.filterMode = FilterMode.Trilinear;
        rtTemp2.filterMode = FilterMode.Trilinear;
        rtTemp3.filterMode = FilterMode.Trilinear;
        rtTemp1.Create();
        rtTemp2.Create();
        rtTemp3.Create();
        CommandBuffer commandBuffer = new CommandBuffer();
        commandBuffer.SetRenderTarget(rtTemp1);
        commandBuffer.ClearRenderTarget(true, true, Color.black);
        commandBuffer.SetProjectionMatrix(md.m_camera.projectionMatrix);
        commandBuffer.SetViewMatrix(md.m_camera.worldToCameraMatrix);
        commandBuffer.DrawRenderer(md.m_mapMeshRenderer, md.m_navmeshMaterial);
        commandBuffer.Blit(rtTemp1, rtTemp2, md.m_findMapOutline_Material);
        commandBuffer.Blit(rtTemp2, md.m_mapTexture, md.m_SDF_Material);
        commandBuffer.Blit(md.m_mapTexture, rtTemp3, md.m_blurX);
        commandBuffer.Blit(rtTemp3, md.m_mapTexture, md.m_blurY);
        commandBuffer.SetRenderTarget(md.m_mapTexture);
        md.m_mapMeshRenderer.enabled = true;
        Graphics.ExecuteCommandBuffer(commandBuffer);
        commandBuffer.Dispose();
        md.m_mapMeshRenderer.enabled = false;
        UnityEngine.Object.Destroy(md.m_mapMeshRenderer.gameObject);
        md.m_mapMeshRenderer = null;
        rtTemp1.Release();
        rtTemp2.Release();
        rtTemp3.Release();
        if (md.m_navmesh != null)
        {
            UnityEngine.Object.Destroy(md.m_navmesh);
            md.m_navmesh = null;
        }
    }

    private Mesh CreateNavMesh(bool flipMesh)
    {
        var nav = NavMesh.CalculateTriangulation();

        var mesh = new Mesh();
        List<int> indices = new();
        for (int i = 0; i < nav.indices.Length; i += 3)
        {
            var a = nav.indices[i + 0];
            var b = nav.indices[i + 1];
            var c = nav.indices[i + 2];

            var pa = nav.vertices[a];
            var pb = nav.vertices[b];
            var pc = nav.vertices[c];
            CalcTriangleProps(pa, pb, pc, out var pAvg, out var heightDiff);

            var dim = Dimension.GetDimensionFromPos(pAvg);
            if (dim == null)
                continue;

            var tolerance = Mathf.Max(1.5f, heightDiff * 1.5f);
            if (IsPositionValid(dim.DimensionIndex, pAvg, tolerance, out _))
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }
        }
        var length = Mathf.Max(nav.vertices.Length, indices.Count);
        mesh.indexFormat = (length >= 65534) ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(nav.vertices);

        if (flipMesh) indices.Reverse();
        mesh.SetTriangles(indices.ToArray(), 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    private void CalcTriangleProps(Vector3 p1, Vector3 p2, Vector3 p3, out Vector3 center, out float heightDifference)
    {
        center = (p1 + p2 + p3) * 0.333333f;

        var lowest = Mathf.Min(p1.y, p2.y, p3.y);
        var highest = Mathf.Max(p1.y, p2.y, p3.y);

        heightDifference = highest - lowest;
    }

    private bool IsPositionValid(eDimensionIndex dimensionIndex, Vector3 position, float voxelSearchTolerance, out AIG_CourseNode courseNode)
    {
        if (!AIG_GeomorphNodeVolume.TryGetGeomorphVolume(0, dimensionIndex, position, out var gnv))
        {
            courseNode = null;
            return false;
        }

        if (!gnv.m_voxelNodeVolume.TryGetPillar(position, out var vnp))
        {
            courseNode = null;
            return false;
        }

        var height = position.y;
        if (!vnp.TryGetVoxelNode(height - voxelSearchTolerance, height + voxelSearchTolerance, out var iNode))
        {
            courseNode = null;
            return false;
        }

        if (!AIG_NodeCluster.TryGetNodeCluster(iNode.ClusterID, out var nodeCluster))
        {
            courseNode = null;
            return false;
        }


        courseNode = nodeCluster.CourseNode;
        return true;
    }

    public override bool Unload()
    {
        _Harmony.UnpatchSelf();
        return base.Unload();
    }
}
