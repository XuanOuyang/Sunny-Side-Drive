using UnityEngine;
using UnityEngine.UI;

public class LowSanityTint : MonoBehaviour
{
    [Tooltip("Drag ScreenTint.shader here")]
    public Shader tintShader;
    public Color tint = new Color(0.35f, 1f, 0.35f);
    [Range(0f, 1f)] public float startsAt = 0.5f;
    [Range(0f, 1f)] public float maxStrength = 0.8f;
    public float fadeSpeed = 1.5f;
    public float flashDuration = 2f;
    public int flashCount = 3;
    [Range(0f, 1f)] public float deadStrength = 0.25f;

    private CarController car;
    private Material material;
    private float strength;
    private Canvas tintCanvas;
    private float flashTimer;
    private bool wasLow;

    private void Start()
    {
        car = FindFirstObjectByType<CarController>();
        if (car == null || tintShader == null)
        {
            Debug.LogWarning("[LowSanityTint] Missing CarController or Tint Shader.", this);
            enabled = false;
            return;
        }

        var canvasGo = new GameObject("Sanity Tint Canvas", typeof(Canvas));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        tintCanvas = canvas;
        canvas.sortingOrder = 5;   // below the HUD (10), so the HUD keeps its colours

        var go = new GameObject("Tint", typeof(Image));
        go.transform.SetParent(canvasGo.transform, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        material = new Material(tintShader);
        material.SetColor("_Color", tint);
        var image = go.GetComponent<Image>();
        image.material = material;
        image.raycastTarget = false;
    }

    private void Update()
    {
        float sanity = car.maxSANITY > 0f ? car.currentSANITY / car.maxSANITY : 1f;
        bool low = sanity <= startsAt;
        if (low && !wasLow) flashTimer = flashDuration;   // just dropped to 50%
        wasLow = low;

        // when dead, draw above the HUD so the dark WRECKED screen doesn't hide the green
        tintCanvas.sortingOrder = car.IsWrecked ? 20 : 5;

        if (car.IsWrecked)
        {
            flashTimer = 0f;
            strength = Mathf.MoveTowards(strength, deadStrength, fadeSpeed * Time.unscaledDeltaTime);
        }
        else if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            float elapsed = flashDuration - flashTimer;
            strength = maxStrength * Mathf.Abs(Mathf.Sin(elapsed * Mathf.PI * flashCount / flashDuration));
        }
        else
        {
            strength = Mathf.MoveTowards(strength, 0f, fadeSpeed * Time.deltaTime);
        }

        material.SetFloat("_Strength", strength);
    }
}