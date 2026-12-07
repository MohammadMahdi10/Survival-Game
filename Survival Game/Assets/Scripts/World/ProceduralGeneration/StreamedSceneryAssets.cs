using UnityEngine;
using System.Collections;
using System.Collections.Generic;
public class StreamedSceneryAssets : MonoBehaviour
{
    private Mesh terrainMesh;
    private Mesh waterMesh;
    private Material terrainMaterial;
    private Texture2D colourMap;

    public void Track(Mesh mesh, Material material, Texture2D texture)
    {
        terrainMesh = mesh;
        terrainMaterial = material;
        colourMap = texture;
        Transform water = transform.Find("DistantSwampWater");
        if (water != null)
        {
            waterMesh = water.GetComponent<MeshFilter>().sharedMesh;
        }
    }

    private void OnDestroy()
    {
        Destroy(terrainMesh);
        Destroy(waterMesh);
        Destroy(terrainMaterial);
        Destroy(colourMap);
    }
}