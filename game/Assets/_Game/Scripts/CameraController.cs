using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RepairTown
{
    // Owns camera gestures and framing; the game resolves taps against its world objects.
    public sealed class CameraController
    {
        private readonly Camera camera;
        private readonly Action<Vector2> onWorldTap;
        private bool mouseDragging;
        private bool touchDragging;
        private int draggedFingerId = -1;
        private float lastMouseX;
        private Vector2 touchStartPosition;
        private Vector2 mouseStartPosition;

        public float TargetX { get; set; }

        public CameraController(Camera camera, Action<Vector2> onWorldTap)
        {
            this.camera = camera;
            this.onWorldTap = onWorldTap;
        }

        public void Tick(float dt, bool ignoreInput, bool portrait)
        {
            if (camera == null) return;
            if (!ignoreInput && Input.touchCount >= 2)
            {
                Touch first = Input.GetTouch(0);
                Touch second = Input.GetTouch(1);
                float previous = Vector2.Distance(first.position - first.deltaPosition, second.position - second.deltaPosition);
                float current = Vector2.Distance(first.position, second.position);
                camera.orthographicSize = Mathf.Clamp(camera.orthographicSize - (current - previous) * 0.012f, 7.8f, 14f);
                touchDragging = false;
                draggedFingerId = -1;
            }
            else if (!ignoreInput && Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began && !touchDragging &&
                        (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject(touch.fingerId)))
                    {
                        touchDragging = true;
                        draggedFingerId = touch.fingerId;
                        touchStartPosition = touch.position;
                    }
                    if (touch.fingerId != draggedFingerId) continue;
                    if (touchDragging && touch.phase == TouchPhase.Moved) Pan(touch.deltaPosition.x);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        if (touch.phase == TouchPhase.Ended && Vector2.Distance(touch.position, touchStartPosition) < 25f)
                            onWorldTap(touch.position);
                        touchDragging = false;
                        draggedFingerId = -1;
                    }
                }
            }
            else if (!ignoreInput)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    mouseDragging = EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
                    lastMouseX = Input.mousePosition.x;
                    mouseStartPosition = Input.mousePosition;
                }
                if (mouseDragging && Input.GetMouseButton(0))
                {
                    Pan(Input.mousePosition.x - lastMouseX);
                    lastMouseX = Input.mousePosition.x;
                }
                if (Input.GetMouseButtonUp(0))
                {
                    if (mouseDragging && Vector2.Distance(Input.mousePosition, mouseStartPosition) < 25f)
                        onWorldTap(Input.mousePosition);
                    mouseDragging = false;
                }
                if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                    camera.orthographicSize = Mathf.Clamp(camera.orthographicSize - Input.mouseScrollDelta.y * 0.65f, 7.8f, 14f);
            }
            Vector3 position = camera.transform.position;
            position.x = Mathf.Lerp(position.x, TargetX - (portrait ? 9f : 16.5f), Mathf.Min(1f, dt * 4f));
            camera.transform.position = position;
        }

        public void Pan(float deltaPixels)
        {
            if (Screen.width <= 0) return;
            float worldWidth = 2f * camera.orthographicSize * camera.aspect;
            TargetX = Mathf.Clamp(TargetX - deltaPixels * worldWidth / Screen.width, -2f, 58f);
        }
    }
}
