using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RepairTown
{
    // Tycoon-style camera: a narrow perspective lens at a fixed angle (depth like commercial idle tycoons),
    // drag to pan in any direction, pinch or wheel to zoom. It opens high over the town; tapping a shop glides
    // down into it, the town button or a pinch goes back up. "Size" keeps its orthographic meaning: half the
    // height of the view, in metres, at the framed ground point.
    public sealed class CameraController
    {
        public const float Pitch = 50f;
        public const float Yaw = 45f;
        // A long lens: enough perspective for depth, little distortion at the edges of a portrait screen.
        public const float FieldOfView = 30f;
        // A workshop's floor centre sits this far behind its centre point; FocusOn frames the floor centre.
        public const float ShopFocusOffset = 0.9f;
        // Shadows reach this far past the framed point so the whole view stays shaded.
        private const float ShadowReach = 48f;
        // The town block: two rows of three plots plus the street in front and the park behind.
        public const float MinTargetX = -12f;
        public const float MaxTargetX = 22f;
        // Low enough to look at the district south of the main street.
        public const float MinTargetZ = -34f;
        public const float MaxTargetZ = 31f; // V43-C: room to look over the bazaar behind the park path
        private const float TapSlop = 25f;
        private const float MaxGlideSpeed = 40f;

        private readonly Camera camera;
        private readonly Action<Vector2> onWorldTap;
        private int pointerId = NoPointer;
        private const int NoPointer = -1;
        private const int MousePointer = -2;
        private Vector2 pressPosition;
        private Vector2 lastPosition;
        private bool dragging;
        private bool tapAllowed;
        private Vector2 glide;
        private float targetSize;
        private float currentSize;
        private float appliedShadowDistance = -1f;
        private float minSize;
        private float maxSize;
        private bool portraitLimits;

        // World point (x, z) the camera frames.
        public float TargetX { get; set; } = -5.5f;
        public float TargetZ { get; set; } = 1.4f + ShopFocusOffset;
        public bool UserPanning { get { return dragging || glide.sqrMagnitude > 0.04f; } }
        // v26 Usta mode: a press the game claims becomes a joystick instead of a pan; a short press is still a tap.
        public Func<Vector2, bool> StickBegin;
        public Action<Vector2> StickDrag;
        public Action StickEnd;
        private bool stickPointer;
        public bool StickHeld { get { return stickPointer; } }
        private float minX = MinTargetX;
        private float maxX = MaxTargetX;
        public float MaxX { get { return maxX; } }
        // Town overview and shop close-up sizes; ZoomedIn tells the game a shop fills the view.
        public float OverviewSize { get { return portraitLimits ? 18f : 15f; } }
        // A portrait close-up must make the repair work legible while keeping the
        // front cash pad and rear parts rack inside the playable viewport.
        public float ShopSize { get { return portraitLimits ? 11.5f : 8f; } }
        public bool ZoomedIn { get { return targetSize < (OverviewSize + ShopSize) * 0.5f; } }

        // Bigger cities have more to look at on both sides of the block.
        public void SetBounds(float min, float max)
        {
            minX = min;
            maxX = max;
            TargetX = Mathf.Clamp(TargetX, minX, maxX);
        }

        public CameraController(Camera camera, Action<Vector2> onWorldTap)
        {
            this.camera = camera;
            this.onWorldTap = onWorldTap;
        }

        public void Configure(bool portrait)
        {
            camera.orthographic = false;
            camera.fieldOfView = FieldOfView;
            camera.transform.rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            SetLimits(portrait);
            targetSize = portrait ? 21f : 15f;
            currentSize = targetSize;
            Snap();
        }

        // Glides down into a shop.
        public void ZoomToShop(Vector3 shopCenter)
        {
            FocusOn(shopCenter);
            targetSize = ShopSize;
        }

        // Back up to the whole town around the current point.
        public void ZoomOut()
        {
            targetSize = OverviewSize;
            glide = Vector2.zero;
        }

        public void FocusOn(Vector3 shopCenter)
        {
            TargetX = Mathf.Clamp(shopCenter.x, minX, maxX);
            TargetZ = Mathf.Clamp(shopCenter.z + ShopFocusOffset, MinTargetZ, MaxTargetZ);
            glide = Vector2.zero;
        }

        public void Snap()
        {
            if (camera == null) return;
            if (targetSize > 0f) currentSize = targetSize;
            ApplyLens();
            camera.transform.position = DesiredPosition();
        }

        public void Tick(float dt, bool ignoreInput, bool portrait)
        {
            if (camera == null) return;
            if (portrait != portraitLimits) SetLimits(portrait);
            if (!ignoreInput) ReadInput(dt);
            if (!dragging && glide.sqrMagnitude > 0.0001f)
            {
                MoveTarget(glide * dt);
                glide = Vector2.Lerp(glide, Vector2.zero, Mathf.Min(1f, dt * 4.5f));
            }
            // Ease-out zoom: quick at first, settling softly.
            currentSize = Mathf.Lerp(currentSize, targetSize, Mathf.Min(1f, dt * 5f));
            ApplyLens();
            // A finger drag follows exactly; shop focus and glides ease in.
            float follow = dragging ? 1f : Mathf.Min(1f, dt * 6f);
            camera.transform.position = Vector3.Lerp(camera.transform.position, DesiredPosition(), follow);
        }

        // Moves the view as if the finger slid right by deltaPixels.
        public void Pan(float deltaPixels)
        {
            MoveTarget(-ScreenToGround(new Vector2(deltaPixels, 0f)));
        }

        private void SetLimits(bool portrait)
        {
            bool overview = targetSize > 0f && !ZoomedIn;
            portraitLimits = portrait;
            if (overview) targetSize = OverviewSize;
            minSize = portrait ? 8f : 6f;
            maxSize = portrait ? 26f : 18f;
            targetSize = Mathf.Clamp(targetSize <= 0f ? (portrait ? 21f : 15f) : targetSize, minSize, maxSize);
        }

        // Camera distance that shows `size` metres of half-height at the framed point.
        private float ViewDistance { get { return Mathf.Max(1f, currentSize) / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad); } }

        // Clip planes and shadow range follow the zoom: close-ups get crisp shadows, the overview keeps them all.
        private void ApplyLens()
        {
            float distance = ViewDistance;
            // Screen-space-camera canvases (captures, mini games) sit 1 unit in front, so the near plane stays closer.
            camera.nearClipPlane = 0.6f;
            camera.farClipPlane = distance + 140f;
            float shadow = Mathf.Round(distance + ShadowReach);
            // The pipeline asset is shared; in the Editor a change would be saved into the project file.
            if (Application.isEditor || Mathf.Abs(shadow - appliedShadowDistance) < 2f) return;
            appliedShadowDistance = shadow;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.shadowDistance = shadow;
        }

        private Vector3 DesiredPosition()
        {
            Vector3 forward = camera.transform.forward;
            Vector3 ground = new Vector3(TargetX, 0f, TargetZ);
            // In portrait the bottom bar is taller than the top HUD; lift the framed point a little.
            Vector3 flatForward = new Vector3(forward.x, 0f, forward.z).normalized;
            ground -= flatForward * (portraitLimits ? 1.6f : 0.4f);
            return ground - forward * ViewDistance;
        }

        private void ReadInput(float dt)
        {
            if (Input.touchCount >= 2) { Pinch(Input.GetTouch(0), Input.GetTouch(1)); return; }
            if (Input.touchCount == 1) { HandleTouch(Input.GetTouch(0), dt); return; }
            if (pointerId >= 0) { pointerId = NoPointer; dragging = false; if (stickPointer) { stickPointer = false; StickEnd?.Invoke(); } }
            HandleMouse(dt);
        }

        private void HandleTouch(Touch touch, float dt)
        {
            if (touch.phase == TouchPhase.Began)
            {
                if (OverUi(touch.fingerId)) { pointerId = NoPointer; return; }
                Begin(touch.fingerId, touch.position, true);
                return;
            }
            if (touch.fingerId != pointerId) return;
            if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary) Move(touch.position, dt);
            else End(touch.position, touch.phase == TouchPhase.Ended);
        }

        private void Pinch(Touch a, Touch b)
        {
            // When one finger lifts, the other keeps panning but can no longer tap.
            if (a.phase == TouchPhase.Ended || a.phase == TouchPhase.Canceled) { Begin(b.fingerId, b.position, false); return; }
            if (b.phase == TouchPhase.Ended || b.phase == TouchPhase.Canceled) { Begin(a.fingerId, a.position, false); return; }
            pointerId = NoPointer;
            dragging = false;
            tapAllowed = false;
            glide = Vector2.zero;
            if (stickPointer) { stickPointer = false; StickEnd?.Invoke(); }
            if (OverUi(a.fingerId) || OverUi(b.fingerId)) return;
            float previous = Vector2.Distance(a.position - a.deltaPosition, b.position - b.deltaPosition);
            float current = Vector2.Distance(a.position, b.position);
            if (previous < 1f || current < 1f) return;
            ZoomAround((a.position + b.position) * 0.5f, Mathf.Clamp(targetSize * previous / current, minSize, maxSize));
        }

        private void HandleMouse(float dt)
        {
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (Input.GetMouseButtonDown(0) && !overUi) Begin(MousePointer, Input.mousePosition, true);
            if (pointerId == MousePointer && Input.GetMouseButton(0)) Move(Input.mousePosition, dt);
            if (pointerId == MousePointer && Input.GetMouseButtonUp(0)) End(Input.mousePosition, true);
            if (!overUi && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
                ZoomAround(Input.mousePosition, Mathf.Clamp(targetSize * (1f - Input.mouseScrollDelta.y * 0.1f), minSize, maxSize));
        }

        private void Begin(int id, Vector2 position, bool canTap)
        {
            pointerId = id;
            pressPosition = position;
            lastPosition = position;
            dragging = !canTap;
            tapAllowed = canTap;
            glide = Vector2.zero;
            stickPointer = canTap && StickBegin != null && StickBegin(position);
        }

        private void Move(Vector2 position, float dt)
        {
            if (stickPointer)
            {
                if ((position - pressPosition).magnitude > TapSlop) tapAllowed = false;
                StickDrag?.Invoke(position - pressPosition);
                return;
            }
            if (!dragging && (position - pressPosition).magnitude > TapSlop)
            {
                dragging = true;
                tapAllowed = false;
                lastPosition = position;
            }
            if (!dragging) return;
            Vector2 step = -ScreenToGround(position - lastPosition);
            lastPosition = position;
            MoveTarget(step);
            if (dt > 0f) glide = Vector2.ClampMagnitude(Vector2.Lerp(glide, step / dt, 0.35f), MaxGlideSpeed);
        }

        private void End(Vector2 position, bool completed)
        {
            if (stickPointer) { stickPointer = false; StickEnd?.Invoke(); }
            if (completed && tapAllowed && !dragging) onWorldTap(position);
            pointerId = NoPointer;
            dragging = false;
            tapAllowed = false;
        }

        // Ground (x, z) distance that a screen movement of the given pixels covers.
        private Vector2 ScreenToGround(Vector2 pixels)
        {
            float height = camera.pixelHeight > 0 ? camera.pixelHeight : Screen.height;
            if (height <= 0f) return Vector2.zero;
            float unitsPerPixel = 2f * currentSize / height;
            float yaw = Yaw * Mathf.Deg2Rad;
            Vector2 right = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
            Vector2 forward = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
            return (right * pixels.x + forward * (pixels.y / Mathf.Sin(Pitch * Mathf.Deg2Rad))) * unitsPerPixel;
        }

        // Zooms so the ground under the fingers (or the mouse) stays under them, like map apps.
        private void ZoomAround(Vector2 screenPoint, float newSize)
        {
            Vector2 offset = screenPoint - new Vector2(camera.pixelWidth * 0.5f, camera.pixelHeight * 0.5f);
            Vector2 before = ScreenToGround(offset);
            targetSize = newSize;
            currentSize = targetSize;
            ApplyLens();
            Vector2 after = ScreenToGround(offset);
            MoveTarget(before - after);
            camera.transform.position = DesiredPosition();
        }

        private void MoveTarget(Vector2 ground)
        {
            TargetX = Mathf.Clamp(TargetX + ground.x, minX, maxX);
            TargetZ = Mathf.Clamp(TargetZ + ground.y, MinTargetZ, MaxTargetZ);
        }

        private static bool OverUi(int fingerId)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
        }
    }
}
