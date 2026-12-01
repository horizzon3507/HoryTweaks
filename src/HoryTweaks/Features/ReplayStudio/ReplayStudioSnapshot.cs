using HoryTweaks.Core.MatchHistory;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Read-only view of the currently open replay studio session. Analysis, scene, export and share
/// integrations receive this snapshot so they never need to reach into Unity objects or duplicate
/// playback state. The record reference is immutable by convention; all mutable transport and
/// camera state is copied into the value type. The file name, world-space camera centre and
/// gameplay-relative directed zoom are included because sidecars and authored scene points are
/// meaningless when expressed only in the studio's transient panel coordinates. CameraZoom remains
/// the raw studio zoom for diagnostics; DirectedCameraZoom is the value scene authoring must persist.
/// </summary>
internal readonly record struct ReplayStudioSnapshot(
    MatchRecord Record,
    string FileName,
    float TimeMs,
    bool Playing,
    float Speed,
    ReplayCameraMode CameraMode,
    byte? FollowedPlayerId,
    float CameraZoom,
    float DirectedCameraZoom,
    Vector2 CameraPan,
    Vector2 CameraWorldCenter,
    bool VisionEnabled,
    bool TrailEnabled);
