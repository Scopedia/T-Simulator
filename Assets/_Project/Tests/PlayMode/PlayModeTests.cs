using System.Collections;
using NUnit.Framework;
using TSim.Runtime.Train;
using TSim.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace TSim.Tests
{
    /// <summary>Sahnede calisan bilesenler: yasam dongusu (Awake/Update/LateUpdate) icinde dogru mu?</summary>
    public class PlayModeTests
    {
        [UnityTest]
        public IEnumerator DayNightCycle_MorningIsBright()
        {
            var go = new GameObject("Gunes", typeof(Light));
            go.AddComponent<DayNightCycle>();          // varsayilan saat 09:00
            yield return null;
            Assert.Greater(DayNightCycle.Daylight, 0.5f);
            Assert.AreEqual(go.GetComponent<Light>(), RenderSettings.sun);
            Object.Destroy(go);
            var moon = GameObject.Find("Ay");
            if (moon != null) Object.Destroy(moon);
        }

        [UnityTest]
        public IEnumerator FollowCamera_ApproachesTargetInLateUpdate()
        {
            var target = new GameObject("Hedef");
            target.transform.position = new Vector3(0f, 0f, 500f);
            var camGo = new GameObject("Kamera", typeof(Camera));
            var follow = camGo.AddComponent<FollowCamera>();
            follow.SetTarget(target.transform);

            float before = Vector3.Distance(camGo.transform.position, target.transform.position);
            for (int i = 0; i < 60; i++) yield return null;
            float after = Vector3.Distance(camGo.transform.position, target.transform.position);

            Assert.Less(after, before);
            Assert.Greater(Vector3.Dot(camGo.transform.forward, (target.transform.position - camGo.transform.position).normalized), 0.9f);
            Object.Destroy(camGo);
            Object.Destroy(target);
        }
    }
}
