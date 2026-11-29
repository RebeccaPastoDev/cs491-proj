using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

[DefaultExecutionOrder(200)]
public class RoverWarningManager : MonoBehaviour
{
    [Header("Monitoring Scripts")]
    public RoverTerrainMonitor terrainMonitor;
    public RoverObstacleMonitor obstacleMonitor;

    public string DisplayText { get; private set; } = "No active warnings";
    public Color DisplayColor { get; private set; } = Color.gray;
    public bool BannerVisible { get; private set; }
    public string BannerText { get; private set; } = "";
    public Color BannerColor { get; private set; }
    public Color BannerBackground { get; private set; }

    [Header("Slope Thresholds")]
    public float cautionSlope = 10f;
    public float warningSlope = 15f;

    [Header("Obstacle Thresholds")]
    public float cautionDistance = 10f;
    public float warningDistance = 5f;

    private readonly Color normalColor =
        new Color32(119, 201, 154, 255);

    private readonly Color cautionColor =
        new Color32(255, 180, 65, 255);

    private readonly Color criticalColor =
        new Color32(255, 100, 100, 255);

    private readonly Color cautionBackground =
        new Color32(61, 43, 23, 240);

    private readonly Color criticalBackground =
        new Color32(66, 29, 35, 240);

    private struct Warning
    {
        public string message;
        public int priority;

        public Warning(string message, int priority)
        {
            this.message = message;
            this.priority = priority;
        }
    }

    void LateUpdate()
    {
        List<Warning> warnings = new List<Warning>();

        // Check terrain slope.
        if (terrainMonitor != null &&
            terrainMonitor.HasGround)
        {
            float slope = terrainMonitor.CurrentSlope;

            if (slope >= warningSlope)
            {
                warnings.Add(new Warning(
                    $"Steep terrain: {slope:F1}°", 2));
            }
            else if (slope >= cautionSlope)
            {
                warnings.Add(new Warning(
                    $"Slope caution: {slope:F1}°", 1));
            }
        }

        // Bridge warnings are informational only; no movement commands.
        bool bridgeMode = obstacleMonitor != null && obstacleMonitor.BridgeMode;
        if (bridgeMode && !obstacleMonitor.BridgeScanAvailable)
            warnings.Add(new Warning("Bridge LiDAR unavailable", 1));

        // Check selected LiDAR source.
        if (obstacleMonitor != null &&
            obstacleMonitor.HasObstacle &&
            (!bridgeMode || obstacleMonitor.BridgeScanAvailable))
        {
            float distance =
                obstacleMonitor.ClosestObstacleDistance;

            string direction =
                obstacleMonitor.ClosestObstacleDirection;

            float critical = bridgeMode ? obstacleMonitor.ActiveWarningDistance : warningDistance;
            float caution = bridgeMode ? obstacleMonitor.ActiveCautionDistance : cautionDistance;
            string source = bridgeMode ? (obstacleMonitor.telemetryHUD.bridgeClient.isLive ? "Live" : "Recorded") : "";
            if (distance <= critical)
            {
                warnings.Add(new Warning(
                    bridgeMode ? $"{source} obstacle: {distance:F2} m" : $"Obstacle {direction}: {distance:F1} m", 2));
            }
            else if (distance <= caution)
            {
                warnings.Add(new Warning(
                    bridgeMode ? $"{source} caution: {distance:F2} m" : $"Obstacle nearby {direction}: {distance:F1} m", 1));
            }
        }

        // Critical warnings appear first.
        warnings.Sort((a, b) =>
            b.priority.CompareTo(a.priority));

        UpdateWarningDisplays(warnings);
    }

    void UpdateWarningDisplays(List<Warning> warnings)
    {
        // No hazards: hide notification banners.
        if (warnings.Count == 0)
        {
            SetSystemWarnings(
                "No active warnings",
                normalColor
            );

            SetBanner(false, "", 0);
            return;
        }

        // Show up to two warnings in Monitoring.
        string message = "";

        int count = Mathf.Min(2, warnings.Count);

        for (int i = 0; i < count; i++)
        {
            if (i > 0)
                message += "\n";

            message += "!!! " + warnings[i].message;
        }

        Color textColor = warnings[0].priority == 2
            ? criticalColor
            : cautionColor;

        SetSystemWarnings(message, textColor);

        // Display highest-priority warning in banner.
        SetBanner(
            true,
            warnings[0].message,
            warnings[0].priority
        );
    }

    void SetSystemWarnings(string message, Color color)
    {
        DisplayText = message;
        DisplayColor = color;
    }

    void SetBanner(bool visible, string message, int priority)
    {
        BannerVisible = visible;
        bool critical = priority == 2;
        BannerText = visible ? $"!!! {(critical ? "CRITICAL" : "CAUTION")}: {message} !!!" : "";
        BannerColor = critical ? criticalColor : cautionColor;
        BannerBackground = critical ? criticalBackground : cautionBackground;
    }
}
