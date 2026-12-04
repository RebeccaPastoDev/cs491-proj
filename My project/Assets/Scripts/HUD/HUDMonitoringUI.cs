using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DefaultExecutionOrder(300)]
public class HUDMonitoringUI : MonoBehaviour
{
    [Header("Shared Sources")]
    public ROSHUD telemetry;
    public RoverTerrainMonitor terrain;
    public RoverObstacleMonitor obstacles;
    public RoverWarningManager warnings;

    [Header("Local HUD")]
    public TMP_Text positionText, speedText, headingText, batteryText;
    public TMP_Text slopeValue, obstacleValue, systemWarningsText;
    public GameObject warningBanner;
    public TMP_Text warningBannerText;
    public Image warningBannerBackground;

    void LateUpdate()
    {
        Set(positionText, telemetry != null ? telemetry.PositionText : "N/A");
        Set(speedText, telemetry != null ? telemetry.SpeedText : "N/A");
        Set(headingText, telemetry != null ? telemetry.HeadingText : "N/A");
        Set(batteryText, telemetry != null ? telemetry.BatteryText : "N/A");
        Set(slopeValue, terrain != null ? terrain.DisplayText : "N/A", terrain != null ? terrain.DisplayColor : Color.gray);
        Set(obstacleValue, obstacles != null ? obstacles.DisplayText : "N/A", obstacles != null ? obstacles.DisplayColor : Color.gray);
        Set(systemWarningsText, warnings != null ? warnings.DisplayText : "Monitoring not configured", warnings != null ? warnings.DisplayColor : Color.gray);
        bool visible = warnings != null && warnings.BannerVisible;
        if (warningBanner != null && warningBanner.activeSelf != visible) warningBanner.SetActive(visible);
        if (visible)
        {
            Set(warningBannerText, warnings.BannerText, warnings.BannerColor);
            if (warningBannerBackground != null) warningBannerBackground.color = warnings.BannerBackground;
        }
    }
    static void Set(TMP_Text target, string value)
    {
        if (target != null) target.text = value;
    }
    static void Set(TMP_Text target, string value, Color color)
    {
        if (target == null) return;
        target.text = value;
        target.color = color;
    }
}
