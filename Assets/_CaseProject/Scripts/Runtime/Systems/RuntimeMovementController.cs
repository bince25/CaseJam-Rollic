using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CaseJam.Runtime
{
    public sealed class RuntimeMovementController
    {
        private readonly MonoBehaviour coroutineHost;
        private readonly float passengerTurnSpeed;
        private readonly string passengerRunBoolParameter;

        private readonly Dictionary<RuntimePassenger, Coroutine> passengerMoveCoroutines = new Dictionary<RuntimePassenger, Coroutine>();
        private readonly Dictionary<RuntimeBus, Coroutine> busMoveCoroutines = new Dictionary<RuntimeBus, Coroutine>();

        public RuntimeMovementController(MonoBehaviour coroutineHost, float passengerTurnSpeed, string passengerRunBoolParameter)
        {
            this.coroutineHost = coroutineHost;
            this.passengerTurnSpeed = passengerTurnSpeed;
            this.passengerRunBoolParameter = passengerRunBoolParameter;
        }

        public void Clear()
        {
            passengerMoveCoroutines.Clear();
            busMoveCoroutines.Clear();
        }

        public void MovePassenger(RuntimePassenger passenger, Vector3 finalTarget, float moveSpeed, Action onComplete)
        {
            List<Vector3> waypoints = new List<Vector3> { finalTarget };
            StartPassengerMove(passenger, waypoints, moveSpeed, onComplete);
        }

        public void MovePassenger(RuntimePassenger passenger, IReadOnlyList<Vector3> waypoints, float moveSpeed, Action onComplete)
        {
            if (waypoints == null || waypoints.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            List<Vector3> copiedWaypoints = new List<Vector3>(waypoints.Count);
            for (int i = 0; i < waypoints.Count; i++)
            {
                copiedWaypoints.Add(waypoints[i]);
            }

            StartPassengerMove(passenger, copiedWaypoints, moveSpeed, onComplete);
        }

        public void MoveBus(RuntimeBus bus, Vector3 target, float moveSpeed, Action onComplete)
        {
            if (bus == null)
            {
                return;
            }

            if (busMoveCoroutines.TryGetValue(bus, out Coroutine running) && running != null)
            {
                coroutineHost.StopCoroutine(running);
            }

            Coroutine routine = coroutineHost.StartCoroutine(MoveAlongWaypoints(bus.transform, new List<Vector3> { target }, moveSpeed, null, () =>
            {
                busMoveCoroutines.Remove(bus);
                onComplete?.Invoke();
            }));

            busMoveCoroutines[bus] = routine;
        }

        public bool IsBusMoving(RuntimeBus bus)
        {
            if (bus == null)
            {
                return false;
            }

            return busMoveCoroutines.TryGetValue(bus, out Coroutine running) && running != null;
        }

        public bool IsPassengerMoving(RuntimePassenger passenger)
        {
            if (passenger == null)
            {
                return false;
            }

            return passengerMoveCoroutines.TryGetValue(passenger, out Coroutine running) && running != null;
        }

        private void StartPassengerMove(RuntimePassenger passenger, List<Vector3> waypoints, float moveSpeed, Action onComplete)
        {
            if (passenger == null)
            {
                return;
            }

            if (passengerMoveCoroutines.TryGetValue(passenger, out Coroutine running) && running != null)
            {
                coroutineHost.StopCoroutine(running);
            }

            Coroutine routine = coroutineHost.StartCoroutine(MoveAlongWaypoints(passenger.transform, waypoints, moveSpeed, passenger, () =>
            {
                passengerMoveCoroutines.Remove(passenger);
                onComplete?.Invoke();
            }));

            passengerMoveCoroutines[passenger] = routine;
        }

        private IEnumerator MoveAlongWaypoints(Transform target, IReadOnlyList<Vector3> waypoints, float speed, RuntimePassenger passengerToAnimate = null, Action onComplete = null)
        {
            speed = Mathf.Max(0.01f, speed);
            Rigidbody rb = target.GetComponent<Rigidbody>();

            if (passengerToAnimate != null)
            {
                SetPassengerRunAnimation(passengerToAnimate, true);
            }

            for (int waypointIndex = 0; waypointIndex < waypoints.Count; waypointIndex++)
            {
                Vector3 endPosition = waypoints[waypointIndex];
                while ((target.position - endPosition).sqrMagnitude > 0.0004f)
                {
                    Vector3 toTarget = endPosition - target.position;
                    Vector3 nextPosition = Vector3.MoveTowards(target.position, endPosition, speed * Time.deltaTime);

                    if (passengerToAnimate != null)
                    {
                        Vector3 flatDirection = new Vector3(toTarget.x, 0f, toTarget.z);
                        if (flatDirection.sqrMagnitude > 0.0001f)
                        {
                            Quaternion targetRotation = Quaternion.LookRotation(flatDirection.normalized, Vector3.up);
                            target.rotation = Quaternion.Slerp(target.rotation, targetRotation, passengerTurnSpeed * Time.deltaTime);
                        }
                    }

                    if (rb != null && !rb.isKinematic)
                    {
                        rb.MovePosition(nextPosition);
                    }
                    else
                    {
                        target.position = nextPosition;
                    }

                    yield return null;
                }

                if (rb != null && !rb.isKinematic)
                {
                    rb.MovePosition(endPosition);
                }
                else
                {
                    target.position = endPosition;
                }
            }

            if (passengerToAnimate != null)
            {
                SetPassengerRunAnimation(passengerToAnimate, false);
            }

            onComplete?.Invoke();
        }

        private void SetPassengerRunAnimation(RuntimePassenger passenger, bool isRunning)
        {
            if (passenger == null)
            {
                return;
            }

            Animator animator = passenger.GetComponentInChildren<Animator>();
            if (animator == null || string.IsNullOrWhiteSpace(passengerRunBoolParameter))
            {
                return;
            }

            animator.SetBool(passengerRunBoolParameter, isRunning);
        } 
    }
}
