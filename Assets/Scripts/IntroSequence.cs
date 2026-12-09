using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class IntroSequence : MonoBehaviour
{
    [Serializable]
    public class Slide
    {
        public Texture2D image;
        [Tooltip("Optional")]
        public AudioClip sound;
    }

    public Slide[] slides;
    public string nextSceneName = "WhiteBox";
    public float secondsPerImage = 1f;
    public float holdSkipOneSeconds = 1f;
    public float holdSkipAllSeconds = 5f;
    private bool skippedOne;
    [Range(0f, 1f)] public float soundVolume = 1f;
    [Tooltip("Untick to let a sound keep playing over the next images")]
    public bool stopSoundOnNextImage = true;

    private RawImage picture;
    private AspectRatioFitter fitter;
    private AudioSource audioSource;
    private int index;
    private float imageTimer, holdTimer;
    private bool finished;

    private void Start()
    {
        BuildScreen();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;// a button already down doesn't count as a new press

        if (slides == null || slides.Length == 0) Finish();
        else Show(0);
    }

    private void Update()
    {
        if (finished) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        if (AnyButtonHeld())
        {
            holdTimer += dt;
            if (holdTimer >= holdSkipAllSeconds) Finish();
            else if (!skippedOne && holdTimer >= holdSkipOneSeconds)
            {
                skippedOne = true;   // only one skip per hold
                Next();
            }
            return;                  // auto advance pauses while holding
        }

        holdTimer = 0f;
        skippedOne = false;

        imageTimer += dt;
        if (imageTimer >= secondsPerImage) Next();
    }

    private void Next()
    {
        if (index + 1 < slides.Length) Show(index + 1);
        else Finish();
    }

    private void Show(int i)
    {
        index = i;
        imageTimer = 0f;

        Texture2D tex = slides[i].image;
        picture.texture = tex;
        picture.enabled = tex != null;
        if (tex != null) fitter.aspectRatio = (float)tex.width / tex.height;

        if (stopSoundOnNextImage) audioSource.Stop();
        if (slides[i].sound != null) audioSource.PlayOneShot(slides[i].sound, soundVolume);
    }

    private void Finish()
    {
        finished = true;
        SceneManager.LoadScene(nextSceneName);
    }

    // Black background with the picture fitted on top
    private void BuildScreen()
    {
        var canvasGo = new GameObject("Intro Canvas", typeof(Canvas));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var back = new GameObject("Background", typeof(Image));
        back.transform.SetParent(canvasGo.transform, false);
        back.GetComponent<Image>().color = Color.black;
        var br = back.GetComponent<RectTransform>();
        br.anchorMin = Vector2.zero;
        br.anchorMax = Vector2.one;
        br.offsetMin = br.offsetMax = Vector2.zero;

        var pic = new GameObject("Picture", typeof(RawImage), typeof(AspectRatioFitter));
        pic.transform.SetParent(back.transform, false);
        picture = pic.GetComponent<RawImage>();
        fitter = pic.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
    }

    // Keyboard, mouse or gamepad
    private static bool AnyButtonHeld()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.anyKey.isPressed) return true;

        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed))
            return true;

        var pad = UnityEngine.InputSystem.Gamepad.current;
        if (pad != null)
            foreach (var control in pad.allControls)
                if (control is UnityEngine.InputSystem.Controls.ButtonControl button && !button.synthetic && button.isPressed)
                    return true;
        return false;
#else
        return Input.anyKey;
#endif
    }
}