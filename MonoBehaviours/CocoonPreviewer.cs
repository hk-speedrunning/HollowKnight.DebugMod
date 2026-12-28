using DebugMod.Hitbox;
using DebugMod.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebugMod.MonoBehaviours;

// TODO: hide preview & lock circle when shade is present
// Could also make retreat circle a second stage.

/// <summary>
/// This is the Shade previewer, but left named as in upstream for conflict avoidance.
/// </summary>
public class CocoonPreviewer : MonoBehaviour
{
    public bool previewEnabled;

    private static readonly List<GameObject> activeCocoonPreviews = [];

    private GameObject cocoon;
    private GameObject compass;

    private CustomSceneManager shadeMarkersScene;
    private GameObject[] shadeMarkers;

    public static void Unload()
    {
        foreach (GameObject cocoon in activeCocoonPreviews)
        {
            if (cocoon) Destroy(cocoon);
        }
        activeCocoonPreviews.Clear();

        if (GameManager._instance is { } gameManager && gameManager.TryGetComponent(out CocoonPreviewer previewer))
        {
            Destroy(previewer);
        }
    }

    public void Update()
    {
        if (!previewEnabled || !HeroController.instance)
        {
            Destroy(cocoon);
            return;
        }

        if (CalculatePosition(out Vector2 position))
        {
            if (!cocoon)
            {
                tk2dSprite prefabSprite = GameManager.instance.sm.hollowShadeObject.GetComponent<tk2dSprite>();
                cocoon = new GameObject("Shade Preview");
                cocoon.transform.position = new Vector3(position.x, position.y, 0.006f);
                tk2dSprite sprite = tk2dSprite.AddComponent(cocoon, prefabSprite.Collection, prefabSprite.spriteId);
                sprite.color = new Color(0.8f, 1f, 1f, 0.6f);
                activeCocoonPreviews.Add(cocoon);

                compass = new GameObject("Compass", typeof(SpriteRenderer));
                compass.transform.parent = cocoon.transform;

                // arrow facing right because the arctan calculates angle relative to +x so using the right arrow means no extra correction
                Texture2D texture = UICommon.images["Arrow"];
                Sprite compassSprite = Sprite.Create(
                    texture,
                    new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    64);

                SpriteRenderer compassRenderer = compass.GetComponent<SpriteRenderer>();
                compassRenderer.sprite = compassSprite;
                compassRenderer.sortingOrder = 32767;

                compass.transform.localScale *= 2;
            }

            cocoon.transform.position = new Vector3(position.x, position.y, cocoon.transform.position.z);

            Vector2 compassPos = HeroController.instance.transform.position + new Vector3(0f, 2f, 0f);
            Vector2 distance = position - compassPos;

            //make sure the compass stays over the player
            compass.transform.position = compassPos;

            //rotate the image to point to the nearest spawn location
            //the rotation on z axis is what we need hence we keep x and y 0
            // the calculation is arctan(y/x) which gives us the angle we need
            compass.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(distance.y, distance.x) * Mathf.Rad2Deg);
        }
        else
        {
            Destroy(cocoon);
        }
    }

    private Vector2 LocalToScreenPoint(Camera camera, GameObject go, Vector2 point)
    {
        Vector2 result = camera.WorldToScreenPoint(go.transform.TransformPoint(point));
        return new Vector2((int)Math.Round(result.x), (int)Math.Round(Screen.height - result.y));
    }

    public void OnGUI()
    {
        if (!previewEnabled || Event.current?.type != EventType.Repaint || Camera.main == null || GameManager.instance == null || GameManager.instance.isPaused)
        {
            return;
        }

        foreach (var preview in activeCocoonPreviews)
        {
            if (!preview) continue;
            Vector2 center = LocalToScreenPoint(Camera.main, preview, Vector2.zero);
            Vector2 right = LocalToScreenPoint(Camera.main, preview, new Vector2(0f + 25f, 0f));
            int radius = (int)Math.Round(Vector2.Distance(center, right));
            Drawing.DrawCircle(center, radius, Color.magenta, HitboxRender.LineWidth, true, Mathf.Clamp(radius / 16, 4, 32));
        }
    }

    // Mirrors the Set Shade state of the Hero Death Anim FSM
    private bool CalculatePosition(out Vector2 position)
    {
        string sceneName = GameManager.instance.GetSceneNameString();
        switch (GameManager.instance.GetCurrentMapZone())
        {
            case "DREAM_WORLD" or "WHITE_PALACE" or "GODS_GLORY":
                position = default;
                return false;
            case "COLOSSEUM":
                position = new Vector2(27.2f, 45.6f);
                return sceneName == "Room_Colosseum_02";
            case "FINAL_BOSS":
                position = new Vector2(219f, 10f);
                return sceneName == "Room_Final_Boss_Atrium";
        }

        if (GameManager.instance.sm != shadeMarkersScene)
        {
            shadeMarkersScene = GameManager.instance.sm;
            shadeMarkers = GameObject.FindGameObjectsWithTag("Shade Marker");
        }

        Vector2 heroPosition = HeroController.instance.transform.position;
        GameObject marker = shadeMarkers
            .OrderBy(m => ((Vector2)m.transform.position - heroPosition).sqrMagnitude)
            .FirstOrDefault();
        if (marker)
        {
            position = marker.transform.position;
            if (marker.LocateMyFSM("Spawn Offset") is { } offset)
            {
                position += new Vector2(offset.FsmVariables.GetFsmFloat("X").Value, offset.FsmVariables.GetFsmFloat("Y").Value);
            }
        }
        else
        {
            position = heroPosition;
        }

        return true;
    }
}