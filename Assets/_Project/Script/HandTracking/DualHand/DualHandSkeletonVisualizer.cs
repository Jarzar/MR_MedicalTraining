using System;
using UnityEngine;

public class DualHandSkeletonVisualizer : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private DualMediaPipeHandClient handClient;

    [SerializeField]
    private Camera interactionCamera;

    [Header("Placement")]
    [SerializeField]
    private float distanceFromCamera = 1.2f;

    [SerializeField]
    private float depthScale = 0.4f;

    [Header("Appearance")]
    [SerializeField]
    private float jointSize = 0.018f;

    [SerializeField]
    private float lineWidth = 0.008f;

    [SerializeField]
    private float smoothingSpeed = 18f;

    [SerializeField]
    private Color leftHandColor =
        new Color(0.1f, 0.7f, 1f, 1f);

    [SerializeField]
    private Color rightHandColor =
        new Color(0.1f, 1f, 0.45f, 1f);

    private HandView leftView;
    private HandView rightView;

    private static readonly int[,] Connections =
    {
        { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 4 },

        { 0, 5 }, { 5, 6 }, { 6, 7 }, { 7, 8 },

        { 5, 9 }, { 9, 10 }, { 10, 11 }, { 11, 12 },

        { 9, 13 }, { 13, 14 }, { 14, 15 }, { 15, 16 },

        { 13, 17 }, { 17, 18 }, { 18, 19 }, { 19, 20 },

        { 0, 17 }
    };

    [Serializable]
    private class HandView
    {
        public GameObject root;
        public Transform[] joints;
        public LineRenderer[] lines;
        public Material material;
        public bool initialized;
    }

    private void Awake()
    {
        leftView = CreateHandView(
            "LeftHandSkeleton",
            leftHandColor
        );

        rightView = CreateHandView(
            "RightHandSkeleton",
            rightHandColor
        );
    }

    private void Update()
    {
        if (
            handClient == null
            || interactionCamera == null
            || !handClient.HasFreshData
        )
        {
            HideView(leftView);
            HideView(rightView);
            return;
        }

        TrackedHandData leftHand = FindHand("Left");
        TrackedHandData rightHand = FindHand("Right");

        DrawHand(leftView, leftHand);
        DrawHand(rightView, rightHand);
    }

    private TrackedHandData FindHand(string handedness)
    {
        DualHandTrackingResult result =
            handClient.LatestResult;

        if (result == null || result.hands == null)
        {
            return null;
        }

        foreach (TrackedHandData hand in result.hands)
        {
            if (
                hand != null
                && string.Equals(
                    hand.handedness,
                    handedness,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return hand;
            }
        }

        return null;
    }

    private void DrawHand(
        HandView view,
        TrackedHandData hand
    )
    {
        if (
            hand == null
            || hand.landmarks == null
            || hand.landmarks.Length < 21
        )
        {
            HideView(view);
            return;
        }

        view.root.SetActive(true);

        float smoothFactor =
            1f - Mathf.Exp(
                -smoothingSpeed * Time.unscaledDeltaTime
            );

        for (int index = 0; index < 21; index++)
        {
            HandLandmarkData landmark =
                hand.landmarks[index];

            float viewportX =
                Mathf.Clamp01(landmark.x);

            float viewportY =
                Mathf.Clamp01(1f - landmark.y);

            float depth = Mathf.Max(
                0.2f,
                distanceFromCamera
                + landmark.z * depthScale
            );

            Vector3 targetPosition =
                interactionCamera.ViewportToWorldPoint(
                    new Vector3(
                        viewportX,
                        viewportY,
                        depth
                    )
                );

            if (!view.initialized)
            {
                view.joints[index].position =
                    targetPosition;
            }
            else
            {
                view.joints[index].position =
                    Vector3.Lerp(
                        view.joints[index].position,
                        targetPosition,
                        smoothFactor
                    );
            }
        }

        view.initialized = true;

        for (
            int index = 0;
            index < Connections.GetLength(0);
            index++
        )
        {
            int startIndex = Connections[index, 0];
            int endIndex = Connections[index, 1];

            view.lines[index].SetPosition(
                0,
                view.joints[startIndex].position
            );

            view.lines[index].SetPosition(
                1,
                view.joints[endIndex].position
            );
        }
    }

    private HandView CreateHandView(
        string objectName,
        Color color
    )
    {
        HandView view = new HandView();

        view.root = new GameObject(objectName);
        view.root.transform.SetParent(
            transform,
            false
        );

        Shader shader = Shader.Find("Sprites/Default");

        if (shader == null)
        {
            shader = Shader.Find("Unlit/Color");
        }

        view.material = new Material(shader);
        view.material.color = color;

        view.joints = new Transform[21];

        for (int index = 0; index < 21; index++)
        {
            GameObject joint =
                GameObject.CreatePrimitive(
                    PrimitiveType.Sphere
                );

            joint.name = $"Joint_{index:00}";
            joint.transform.SetParent(
                view.root.transform,
                false
            );

            joint.transform.localScale =
                Vector3.one * jointSize;

            Collider collider =
                joint.GetComponent<Collider>();

            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }

            Renderer renderer =
                joint.GetComponent<Renderer>();

            renderer.sharedMaterial = view.material;

            view.joints[index] = joint.transform;
        }

        int connectionCount =
            Connections.GetLength(0);

        view.lines =
            new LineRenderer[connectionCount];

        for (
            int index = 0;
            index < connectionCount;
            index++
        )
        {
            GameObject lineObject =
                new GameObject($"Line_{index:00}");

            lineObject.transform.SetParent(
                view.root.transform,
                false
            );

            LineRenderer line =
                lineObject.AddComponent<LineRenderer>();

            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = lineWidth;
            line.endWidth = lineWidth;
            line.numCapVertices = 4;
            line.sharedMaterial = view.material;
            line.startColor = color;
            line.endColor = color;

            view.lines[index] = line;
        }

        view.root.SetActive(false);

        return view;
    }

    private void HideView(HandView view)
    {
        if (view == null || view.root == null)
        {
            return;
        }

        view.root.SetActive(false);
        view.initialized = false;
    }
}