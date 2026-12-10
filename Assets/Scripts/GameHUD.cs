using UnityEngine;
using UnityEngine.UI;

// In-game HUD styled like a car's instrument cluster.
public class GameHUD : MonoBehaviour
{
    [SerializeField] private CarController car;
    [SerializeField] private SaveManager saveManager;
    [SerializeField] private bool hideCarDebugText = true;
    [Tooltip("Size of the dashboard at the bottom. Lower = smaller, so you can see more of the car")]
    [Range(0.4f, 1f)][SerializeField] private float dashboardScale = 0.7f;
    [Tooltip("Size of the kills card and pause hint at the top")]
    [Range(0.4f, 1f)][SerializeField] private float topScale = 0.85f;

    private Gauge speedo, fuelGauge, SANITYGauge;
    private Text[] gearLetters;
    private Lamp fuelLamp, damageLamp, driftLamp;
    private Text killsNumber, bestText, driftText;
    private RectTransform killsCard;

    [Tooltip("How many zombies you need to kill to beat the level")]
    [SerializeField] private int killGoal = 26;
    private RectTransform checkBadge;      // green check that appears left of the number at the goal
    private Image killStripe;
    private Text goalBanner;
    private RectTransform babyModeTag;
    private bool goalReached;
    private float goalBannerTimer;
    private Image hitFlash;
    private RectTransform wreckedScreen, outOfFuelScreen;
    private Text wreckedScore;

    private int lastKills = -1;
    private float killPop;
    private float shownSpeed;
    private bool shownMph;

    // setup
    private void Start()
    {
        if (car == null) car = FindFirstObjectByType<CarController>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (car != null && hideCarDebugText) car.showDebugHUD = false;
        if (FindFirstObjectByType<PauseMenu>() == null) gameObject.AddComponent<PauseMenu>();
        GameSettings.Apply();
        Build();
    }

    private void Build()
    {
        Transform root = UIKit.CreateCanvas("HUD Canvas", 10).transform;

        // Red flash around the edges when a zombie hits the car
        hitFlash = UIKit.Img(root, "Hit Flash", UIKit.Vignette, UIKit.WithAlpha(UIKit.Red, 0f));
        UIKit.Stretch(hitFlash.rectTransform);

        // Instrument cluster (bottom center)
        var cluster = UIKit.NewRect("Instrument Cluster", root);
        UIKit.Place(cluster, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(940, 330));
        cluster.localScale = new Vector3(dashboardScale, dashboardScale, 1f);   // shrinks toward the bottom edge
        var clusterBg = cluster.gameObject.AddComponent<Image>();
        clusterBg.sprite = UIKit.Rounded; clusterBg.type = Image.Type.Sliced; clusterBg.color = UIKit.PanelDark;
        var trim = UIKit.Img(cluster, "Trim", UIKit.Rounded, UIKit.Sun);
        UIKit.Place(trim.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(200, 8));

        speedo = Gauge.Build(cluster, "Speedometer", new Vector2(0, 30), 290f, 8, 4, 62);
        fuelGauge = Gauge.Build(cluster, "Fuel Gauge", new Vector2(-310, 40), 190f, 4, 2, 36);
        SANITYGauge = Gauge.Build(cluster, "SANITY Gauge", new Vector2(310, 40), 190f, 4, 2, 36);
        fuelGauge.SetTickLabels(new[] { "E", "", "1/2", "", "F" });
        SANITYGauge.SetTickLabels(new[] { "0", "", "", "", "100" });
        fuelGauge.SetUnit("FUEL");
        SANITYGauge.SetUnit("SANITY");
        UpdateSpeedLabels();

        // Gear letters under the speed number
        gearLetters = new Text[3];
        string[] gears = { "R", "N", "D" };
        for (int i = 0; i < 3; i++)
        {
            gearLetters[i] = UIKit.Label(speedo.root, gears[i], 26, UIKit.Muted);
            UIKit.Center(gearLetters[i].rectTransform, new Vector2(-36 + i * 36, -134), new Vector2(34, 34));
        }

        // Warning lights along the bottom of the cluster
        fuelLamp = Lamp.Build(cluster, "LOW FUEL", new Vector2(-220, 22), UIKit.Orange);
        damageLamp = Lamp.Build(cluster, "DAMAGE", new Vector2(0, 22), UIKit.Red);
        driftLamp = Lamp.Build(cluster, "DRIFT", new Vector2(220, 22), UIKit.Green);

        // Zombie goal card (top right): ZOMBIES + "00 / 26", green check when the goal is reached
        killsCard = UIKit.NewRect("Zombie Goal Card", root);
        UIKit.Place(killsCard, new Vector2(1f, 1f), new Vector2(-30, -30), new Vector2(330, 130));
        var kbg = killsCard.gameObject.AddComponent<Image>();
        kbg.sprite = UIKit.Rounded; kbg.type = Image.Type.Sliced; kbg.color = UIKit.PanelDark;
        killStripe = UIKit.Img(killsCard, "Stripe", UIKit.Rounded, UIKit.Red);
        UIKit.Place(killStripe.rectTransform, new Vector2(0f, 0.5f), new Vector2(14, 0), new Vector2(10, 94));
        Text kLabel = UIKit.Label(killsCard, "ZOMBIES", 24, UIKit.Muted, TextAnchor.UpperLeft);
        UIKit.Place(kLabel.rectTransform, new Vector2(0f, 1f), new Vector2(40, -14), new Vector2(200, 30));
        bestText = UIKit.Label(killsCard, "BEST 0", 20, UIKit.Sun, TextAnchor.UpperRight);
        UIKit.Place(bestText.rectTransform, new Vector2(1f, 1f), new Vector2(-20, -16), new Vector2(140, 30));
        killsNumber = UIKit.Label(killsCard, "00 / " + killGoal.ToString("00"), 56, UIKit.Cream, TextAnchor.MiddleLeft);
        UIKit.Place(killsNumber.rectTransform, new Vector2(0f, 0f), new Vector2(40, 10), new Vector2(260, 70));
        checkBadge = BuildCheckBadge(killsCard);
        UIKit.Place(checkBadge, new Vector2(0f, 0f), new Vector2(40, 17), new Vector2(56, 56));
        checkBadge.gameObject.SetActive(false);

        // Pause hint (top left)
        var pill = UIKit.Img(root, "Pause Hint", UIKit.Rounded, UIKit.WithAlpha(UIKit.PanelDark, 0.7f));
        UIKit.Place(pill.rectTransform, new Vector2(0f, 1f), new Vector2(30, -30), new Vector2(200, 50));
        pill.rectTransform.localScale = new Vector3(topScale, topScale, 1f);
        Text pauseHint = UIKit.Label(pill.rectTransform, "ESC  PAUSE", 22, UIKit.Cream);
        UIKit.Stretch(pauseHint.rectTransform);

        // Baby mode tag (top left, under the pause hint) so it's clear the extra keys are on
        var tag = UIKit.Img(root, "Baby Mode Tag", UIKit.Rounded, UIKit.WithAlpha(UIKit.Teal, 0.85f));
        UIKit.Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(30, -88), new Vector2(380, 44));
        tag.rectTransform.localScale = new Vector3(topScale, topScale, 1f);
        Text tagText = UIKit.Label(tag.rectTransform, "BABY MODE   F FLIP  ·  TAB SAVE", 20, UIKit.Ink);
        UIKit.Stretch(tagText.rectTransform);
        babyModeTag = tag.rectTransform;

        // "All zombies down" banner when the goal is reached
        goalBanner = UIKit.ShadowLabel(root, "ALL " + killGoal + " ZOMBIES DOWN!", 64, UIKit.Green);
        UIKit.Place(goalBanner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -260), new Vector2(1200, 90));
        goalBanner.gameObject.SetActive(false);

        // drift
        driftText = UIKit.ShadowLabel(root, "DRIFT!", 72, UIKit.Green);
        UIKit.Place(driftText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(600, 100));

        // out of fuel
        outOfFuelScreen = UIKit.NewRect("Out Of Fuel", root);
        UIKit.Center(outOfFuelScreen, new Vector2(0, 170), new Vector2(1200, 200));
        Text oof = UIKit.ShadowLabel(outOfFuelScreen, "OUT OF FUEL", 90, UIKit.Orange);
        UIKit.Center(oof.rectTransform, new Vector2(0, 30), new Vector2(1200, 110));
        Text oofHint = UIKit.ShadowLabel(outOfFuelScreen, "Roll into a gas can, or press ENTER to start over", 32, UIKit.Cream);
        UIKit.Center(oofHint.rectTransform, new Vector2(0, -50), new Vector2(1200, 50));

        // wrecked
        wreckedScreen = UIKit.NewRect("Wrecked", root);
        UIKit.Stretch(wreckedScreen);
        var wdim = UIKit.Img(wreckedScreen, "Dim", UIKit.Square, new Color(0.05f, 0.03f, 0.06f, 0.65f));
        UIKit.Stretch(wdim.rectTransform);
        Text wt = UIKit.ShadowLabel(wreckedScreen, "You've Become A ZOMBIE", 140, UIKit.Red);
        UIKit.Center(wt.rectTransform, new Vector2(0, 120), new Vector2(1400, 170));
        wreckedScore = UIKit.ShadowLabel(wreckedScreen, "", 40, UIKit.Cream);
        UIKit.Center(wreckedScore.rectTransform, new Vector2(0, 10), new Vector2(1400, 60));
        Text wHint = UIKit.Label(wreckedScreen, "ENTER  TRY AGAIN        ESC  MENU", 30, UIKit.Sun);
        UIKit.Center(wHint.rectTransform, new Vector2(0, -80), new Vector2(1400, 50));
    }

    // every frame
    private void Update()
    {
        if (car == null || speedo == null) return;
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        // Speed units can change from the Settings menu
        if (GameSettings.UseMph != shownMph) UpdateSpeedLabels();

        // speedometer
        float speed = car.SpeedKmh * (shownMph ? 0.621371f : 1f);
        shownSpeed = Mathf.Lerp(shownSpeed, speed, 12f * dt);               // smooth needle
        float speedT = Mathf.Clamp01(shownSpeed / DialMax);
        Color speedColor = speedT < 0.5f ? Color.Lerp(UIKit.Sun, UIKit.Orange, speedT * 2f)
                                         : Color.Lerp(UIKit.Orange, UIKit.Red, (speedT - 0.5f) * 2f);
        speedo.Set(speedT, Mathf.RoundToInt(speed).ToString(), speedColor);

        // Gear: R when rolling backwards, N when stopped, D when moving forward
        float forward = Vector3.Dot(car.Velocity, car.transform.forward);
        int gear = car.SpeedKmh < 1f ? 1 : (forward < 0f ? 0 : 2);
        for (int i = 0; i < 3; i++)
        {
            gearLetters[i].color = i == gear ? UIKit.Sun : UIKit.Muted;
            gearLetters[i].fontSize = i == gear ? 32 : 24;
        }

        // Fuel + SANITY
        float fuelT = car.maxFuel > 0f ? Mathf.Clamp01(car.currentFuel / car.maxFuel) : 0f;
        float hpT = car.maxSANITY > 0f ? Mathf.Clamp01(car.currentSANITY / car.maxSANITY) : 0f;
        bool lowFuel = fuelT < 0.2f;
        bool lowSANITY = hpT < 0.25f;

        fuelGauge.Set(fuelT, Mathf.CeilToInt(fuelT * 100f) + "%", lowFuel ? UIKit.Red : UIKit.Hex("FFB547"));
        Color hpColor = hpT > 0.5f ? Color.Lerp(UIKit.Sun, UIKit.Green, (hpT - 0.5f) * 2f)
                                   : Color.Lerp(UIKit.Red, UIKit.Sun, hpT * 2f);
        SANITYGauge.Set(hpT, Mathf.CeilToInt(car.currentSANITY).ToString(), hpColor);

        // Warning lights 
        bool blink = Mathf.Repeat(t, 0.6f) < 0.35f;
        fuelLamp.Set(lowFuel, lowFuel && fuelT < 0.1f && !blink);
        damageLamp.Set(lowSANITY, lowSANITY && !blink);
        driftLamp.Set(car.IsDrifting, false);

        // Zombie goal (top right)
        if (saveManager != null)
        {
            int kills = saveManager.RunKills;
            if (lastKills >= 0 && kills > lastKills) killPop = 1f;   // pop on a new kill
            lastKills = kills;

            bool done = kills >= killGoal;
            if (done && !goalReached) goalBannerTimer = 3f;          // just reached the goal
            goalReached = done;                                       // (can drop again if you lose points)

            killsNumber.text = Mathf.Min(kills, 99).ToString("00") + " / " + killGoal.ToString("00");
            bestText.text = "BEST " + saveManager.BestRunKills;
        }
        killPop = Mathf.MoveTowards(killPop, 0f, dt * 3f);
        float pop = topScale * (1f + 0.18f * Mathf.Sin(killPop * Mathf.PI));
        killsCard.localScale = new Vector3(pop, pop, 1f);

        // Goal reached: green check to the left of the number, number and stripe turn green
        checkBadge.gameObject.SetActive(goalReached);
        killsNumber.rectTransform.anchoredPosition = new Vector2(goalReached ? 106f : 40f, 10f);
        killsNumber.color = goalReached ? UIKit.Green : Color.Lerp(UIKit.Cream, UIKit.Sun, killPop);
        killStripe.color = goalReached ? UIKit.Green : UIKit.Red;

        goalBannerTimer = Mathf.Max(0f, goalBannerTimer - dt);
        goalBanner.gameObject.SetActive(goalBannerTimer > 0f);
        if (goalBannerTimer > 0f)
        {
            float gs = 1f + 0.05f * Mathf.Sin(t * 8f);
            goalBanner.rectTransform.localScale = new Vector3(gs, gs, 1f);
        }

        babyModeTag.gameObject.SetActive(GameSettings.BabyMode);

        // Hit flash / low SANITY pulse 
        float sinceHit = Time.time - car.LastDamageTime;
        float flash = sinceHit < 0.4f ? 0.55f * (1f - sinceHit / 0.4f) : 0f;
        float pulse = lowSANITY && !car.IsWrecked ? 0.18f + 0.12f * Mathf.Sin(t * 5f) : 0f;
        hitFlash.color = UIKit.WithAlpha(UIKit.Red, Mathf.Max(flash, pulse));

        // Messages 
        driftText.gameObject.SetActive(car.IsDrifting && !car.IsWrecked);
        if (car.IsDrifting)
        {
            float ds = 1f + 0.06f * Mathf.Sin(t * 12f);
            driftText.rectTransform.localScale = new Vector3(ds, ds, 1f);
        }

        wreckedScreen.gameObject.SetActive(car.IsWrecked);
        outOfFuelScreen.gameObject.SetActive(car.OutOfFuel && !car.IsWrecked);
        if (car.IsWrecked && saveManager != null)
            wreckedScore.text = "ZOMBIES THIS RUN: " + saveManager.RunKills + "     BEST: " + saveManager.BestRunKills;

        // Enter restarts once the run is over
        if ((car.IsWrecked || car.OutOfFuel) && !PauseMenu.IsPaused && UIKit.EnterPressed() && saveManager != null)
            saveManager.RestartRun();
    }

    // Green circle with a check mark drawn from two bars 
    private static RectTransform BuildCheckBadge(Transform parent)
    {
        var badge = UIKit.Img(parent, "Goal Check", UIKit.Circle, UIKit.Green).rectTransform;
        // short stroke (down-right) and long stroke (up-right), meeting at the bottom of the check
        AddBar(badge, new Vector2(-9f, -3f), 17f, -45f);
        AddBar(badge, new Vector2(5f, 2f), 30f, 45f);
        return badge;
    }

    private static void AddBar(RectTransform parent, Vector2 center, float length, float angle)
    {
        var bar = UIKit.Img(parent, "Check Stroke", UIKit.Rounded, UIKit.Ink).rectTransform;
        UIKit.Center(bar, center, new Vector2(length, 7f));
        bar.localEulerAngles = new Vector3(0f, 0f, angle);
    }

    // Dial goes to 160 km/h or 120 mph
    private float DialMax => shownMph ? 120f : 160f;

    private void UpdateSpeedLabels()
    {
        shownMph = GameSettings.UseMph;
        string[] labels = new string[9];
        for (int i = 0; i <= 8; i++) labels[i] = Mathf.RoundToInt(DialMax * i / 8f).ToString();
        speedo.SetTickLabels(labels);
        speedo.SetUnit(shownMph ? "MPH" : "KM/H");
    }

    // Gauge (dial with needle) 
    private class Gauge
    {
        private const float Sweep = 270f;   // dial goes from -135 deg (bottom left) to +135 deg (bottom right)

        public RectTransform root;
        private Image valueArc;
        private RectTransform needle;
        private Text valueText, unitText;
        private Text[] tickLabels;
        private float radius;

        public static Gauge Build(Transform parent, string name, Vector2 pos, float size, int majorTicks, int minorPerMajor, int valueFontSize)
        {
            var g = new Gauge();
            g.radius = size * 0.5f;
            g.root = UIKit.NewRect(name, parent);
            UIKit.Center(g.root, pos, new Vector2(size, size));

            var face = UIKit.Img(g.root, "Face", UIKit.Circle, UIKit.PanelMid);
            UIKit.Stretch(face.rectTransform);
            var rim = UIKit.Img(g.root, "Rim", UIKit.ThinRing, UIKit.WithAlpha(UIKit.Cream, 0.15f));
            UIKit.Stretch(rim.rectTransform);

            // background track + colored value arc
            MakeArc(g.root, "Track", size * 0.88f, UIKit.WithAlpha(Color.white, 0.10f)).fillAmount = Sweep / 360f;
            g.valueArc = MakeArc(g.root, "Value", size * 0.88f, UIKit.Sun);

            // tick marks
            int count = majorTicks * minorPerMajor;
            for (int i = 0; i <= count; i++)
            {
                bool major = i % minorPerMajor == 0;
                float angle = -Sweep / 2f + Sweep * i / count;
                var holder = UIKit.NewRect("Tick", g.root);
                UIKit.Center(holder, Vector2.zero, Vector2.zero);
                holder.localEulerAngles = new Vector3(0f, 0f, -angle);
                float len = major ? size * 0.09f : size * 0.05f;
                var tick = UIKit.Img(holder, "Mark", UIKit.Square, major ? UIKit.Cream : UIKit.WithAlpha(UIKit.Cream, 0.5f));
                UIKit.Center(tick.rectTransform, new Vector2(0f, g.radius * 0.80f - len / 2f), new Vector2(major ? 4f : 2f, len));
            }

            // numbers around the dial (one per major tick)
            g.tickLabels = new Text[majorTicks + 1];
            for (int i = 0; i <= majorTicks; i++)
            {
                float a = (-Sweep / 2f + Sweep * i / majorTicks) * Mathf.Deg2Rad;
                float r = g.radius * 0.56f;
                Text lbl = UIKit.Label(g.root, "", Mathf.RoundToInt(size * 0.075f), UIKit.WithAlpha(UIKit.Cream, 0.8f));
                UIKit.Center(lbl.rectTransform, new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r), new Vector2(60, 30));
                g.tickLabels[i] = lbl;
            }

            // needle + center cap
            g.needle = UIKit.Img(g.root, "Needle", UIKit.Rounded, UIKit.Red).rectTransform;
            g.needle.anchorMin = g.needle.anchorMax = new Vector2(0.5f, 0.5f);
            g.needle.pivot = new Vector2(0.5f, 0.12f);
            g.needle.anchoredPosition = Vector2.zero;
            g.needle.sizeDelta = new Vector2(Mathf.Max(6f, size * 0.03f), g.radius * 0.82f);
            var cap = UIKit.Img(g.root, "Cap", UIKit.Circle, UIKit.Cream);
            UIKit.Center(cap.rectTransform, Vector2.zero, new Vector2(size * 0.1f, size * 0.1f));

            // big number + unit in the open space at the bottom of the dial
            g.valueText = UIKit.Label(g.root, "0", valueFontSize, UIKit.Cream);
            UIKit.Center(g.valueText.rectTransform, new Vector2(0, -g.radius * 0.36f), new Vector2(size, valueFontSize + 10));
            g.unitText = UIKit.Label(g.root, "", Mathf.RoundToInt(size * 0.075f), UIKit.Muted);
            UIKit.Center(g.unitText.rectTransform, new Vector2(0, -g.radius * 0.70f), new Vector2(size, 30));
            return g;
        }

        // A ring filled clockwise from the bottom-left
        private static Image MakeArc(Transform parent, string name, float size, Color color)
        {
            var arc = UIKit.Img(parent, name, UIKit.Ring, color);
            UIKit.Center(arc.rectTransform, Vector2.zero, new Vector2(size, size));
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Bottom;
            arc.fillClockwise = true;
            arc.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);   // start at bottom-left
            arc.fillAmount = 0f;
            return arc;
        }

        public void SetTickLabels(string[] labels)
        {
            for (int i = 0; i < tickLabels.Length; i++)
                tickLabels[i].text = i < labels.Length ? labels[i] : "";
        }

        public void SetUnit(string unit) => unitText.text = unit;

        public void Set(float t, string value, Color color)
        {
            t = Mathf.Clamp01(t);
            valueArc.fillAmount = t * Sweep / 360f;
            valueArc.color = color;
            needle.localEulerAngles = new Vector3(0f, 0f, -(-Sweep / 2f + Sweep * t));
            valueText.text = value;
        }
    }

    // Warning light
    private class Lamp
    {
        private Image bg;
        private Text label;
        private Color onColor;

        public static Lamp Build(Transform parent, string text, Vector2 pos, Color onColor)
        {
            var l = new Lamp { onColor = onColor };
            l.bg = UIKit.Img(parent, text + " Lamp", UIKit.Rounded, UIKit.PanelMid);
            UIKit.Place(l.bg.rectTransform, new Vector2(0.5f, 0f), pos, new Vector2(170, 40));
            l.bg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            l.label = UIKit.Label(l.bg.rectTransform, text, 20, UIKit.Muted);
            UIKit.Stretch(l.label.rectTransform);
            return l;
        }

        public void Set(bool on, bool dimmed)
        {
            bool lit = on && !dimmed;
            bg.color = lit ? onColor : UIKit.PanelMid;
            label.color = lit ? UIKit.Ink : UIKit.WithAlpha(UIKit.Muted, 0.7f);
        }
    }
}