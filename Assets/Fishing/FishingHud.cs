using UnityEngine;
using UnityEngine.UI;
using Phase = FishingRound.Phase;

internal sealed class FishingHud
{
    static readonly Color Ink = new Color32(9, 34, 49, 242);
    static readonly Color Mint = new Color32(67, 237, 177, 255);
    static readonly Color Gold = new Color32(255, 195, 72, 255);
    readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    readonly RectTransform root, meter, zone, marker, fill, progress;
    readonly Text title, caption, count;
    readonly Image band;
    readonly Texture2D markerTexture;
    public void SetVisible(bool visible)
    {
        if (root) root.gameObject.SetActive(visible);
    }
    public void Dispose()
    {
        if (root) Object.Destroy(root.gameObject);
        if (markerTexture) Object.Destroy(markerTexture);
    }

    public FishingHud(Camera camera)
    {
        root = new GameObject("Рыбалка", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        root.SetParent(camera.transform, false);
        root.localPosition = new Vector3(-.55f, -.48f, 1.4f);
        root.localScale = Vector3.one * .0018f;
        root.sizeDelta = new Vector2(740, 164);
        Box(root, "Panel", 0, 0, 740, 164, Ink);
        Box(root, "Accent", -367, 0, 6, 164, Mint);
        title = Label(-76, 50, 540, 30, Color.white);
        count = Label(266, 50, 160, 23, Gold);
        count.alignment = TextAnchor.MiddleRight;
        caption = Label(0, -48, 690, 23, new Color32(204,232,240,255));
        meter = Box(root, "Track", 0, 5, 680, 32, new Color32(41,81,104,255));
        zone = Box(meter, "Zone", 0, 0, 180, 32, Mint);
        band = zone.GetComponent<Image>();
        marker = new GameObject("Fish", typeof(RectTransform)).GetComponent<RectTransform>();
        marker.SetParent(meter,false);
        marker.sizeDelta = new Vector2(48,28);
        var icon = marker.gameObject.AddComponent<RawImage>();
        markerTexture = FishMarker.Create();
        icon.texture = markerTexture;
        icon.raycastTarget = false;
        progress = Box(root, "Progress", 0, -19, 680, 6, new Color32(41,81,104,255));
        fill = Box(progress, "Fill", -340, 0, 0, 6, Gold);
        fill.pivot = new Vector2(0,.5f);
    }

    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.sizeDelta = new Vector2(w,h);
        rect.anchoredPosition = new Vector2(x,y);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    Text Label(float x, float y, float width, int size, Color color)
    {
        var label = new GameObject("Label",typeof(RectTransform)).AddComponent<Text>();
        label.rectTransform.SetParent(root,false);
        label.rectTransform.sizeDelta = new Vector2(width,60);
        label.rectTransform.anchoredPosition = new Vector2(x,y);
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    public void Draw(FishingRound round, bool motion, int journalIndex)
    {
        bool fight = round.State == Phase.Fight;
        meter.gameObject.SetActive(fight);
        bool charging = round.State == Phase.Charging;
        progress.gameObject.SetActive(fight || charging);
        title.color = round.State == Phase.Bite ? Gold : Color.white;
        count.text = $"Улов   {round.Caught}";
        caption.rectTransform.anchoredPosition = new Vector2(0, fight || charging ? -48 : -15);
        switch (round.State)
        {
            case Phase.Ready:
                if (journalIndex >= 0)
                {
                    var kind = FishingGrounds.Kinds[journalIndex];
                    float best = round.Record(journalIndex);
                    title.text = $"{journalIndex + 1}/{FishingGrounds.Kinds.Length}   " + (best > 0 ? kind.Name : "Не поймана");
                    caption.text = FishingGrounds.Name(kind.Habitat) + (best > 0 ? $"    •    Рекорд {best:F2} кг" : "    •    Ищи этот вид здесь");
                    break;
                }
                title.text = $"На берегу    •    Виды {round.Discovered}/{FishingGrounds.Kinds.Length}";
                caption.text = round.Elapsed % 10 < 6
                    ? "Зажми кнопку для заброса    •    Крутилка — журнал"
                    : "WASD — ходьба    ПКМ — обзор    Колесо — журнал";
                break;
            case Phase.Charging:
                title.text = $"{FishingGrounds.Name(round.Area)}    •    {round.Distance:F1} м";
                fill.sizeDelta = new Vector2(680 * round.Power,6);
                caption.text = round.Area == Water.Land ? "До воды пока не долетит" :
                    motion ? "Взмахни и отпусти. Без взмаха — отмена" : "Отпусти для заброса    •    Esc / Q — отмена";
                break;
            case Phase.TooShort:
                title.text = "До воды не долетит";
                caption.text = "Подойди к берегу или забрось дальше";
                break;
            case Phase.Flight:
            case Phase.Waiting:
                title.text = $"{FishingGrounds.Name(round.Area)}    •    {round.Distance:F1} м";
                caption.text = "Жди поклёвки    •    Нажми, чтобы смотать леску";
                break;
            case Phase.Approach:
                title.text = $"Рыба рядом    •    {FishingGrounds.Name(round.Area)}";
                caption.text = "Следи за поплавком. Подсекай, когда он нырнёт!";
                break;
            case Phase.Bite:
                title.text = "Клюёт!  Подсекай!";
                caption.text = "Нажми кнопку удочки, ЛКМ или пробел";
                break;
            case Phase.Fight:
                var reel = round.Fight;
                title.text = $"Вываживание    {reel.Progress:P0}    •    {Mathf.CeilToInt(ReelFight.TimeLimit - round.Elapsed)} с";
                caption.text = reel.CancelHeld > 0 ? $"Отпустить рыбу через {ReelFight.CancelTime - reel.CancelHeld:F1} с" :
                    reel.KnobMode ? "Крути катушку    •    Зажми кнопку для отмены" : "Держи рыбку в зоне    •    ЛКМ, пробел или стрелки";
                zone.sizeDelta = new Vector2(1360 * reel.Radius,32);
                zone.anchoredPosition = new Vector2(680 * (reel.Zone - .5f),0);
                marker.anchoredPosition = new Vector2(680 * (reel.Fish - .5f),0);
                marker.localRotation = Quaternion.Euler(0,0,5 * Mathf.Sin(round.Elapsed * 5));
                band.color = reel.Inside ? Mint : new Color32(223,102,72,255);
                fill.sizeDelta = new Vector2(680 * reel.Progress,6);
                break;
            case Phase.Landing:
                title.text = "Есть! Вытаскиваем…";
                caption.text = $"{round.Kind.Name}    •    {round.Weight:F2} кг";
                break;
            case Phase.Caught:
                title.text = $"{round.Kind.Name}   •   {round.Weight:F2} кг";
                caption.text = (round.NewSpecies ? "Новый вид!" : round.NewRecord ? "Новый рекорд!" : "В улове") +
                    $"    •    {FishingGrounds.Name(round.Area)}    •    {round.Distance:F1} м";
                break;
            default:
                title.text = "Рыба ушла";
                caption.text = "Кнопка удочки или пробел — новый заброс";
                break;
        }
    }
}
