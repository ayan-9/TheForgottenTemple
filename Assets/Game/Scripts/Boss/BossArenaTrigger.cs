using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Starts the boss encounter when the player steps into the arena: seals the entrance, plays the
    /// introduction cinematic (camera fly-in, guardian rises and laughs, title card) then starts the fight.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class BossArenaTrigger : MonoBehaviour
    {
        public BossAI boss;
        public DoorUnlockSystem entranceDoor;
        public Transform cameraStart;
        public string bossName = "THE JOKER GUARDIAN";
        BoxCollider zone;
        bool fired;

        void Awake() { zone = GetComponent<BoxCollider>(); zone.isTrigger = true; }

        void Update()
        {
            if (fired || !PlayerQuery.InCollider(zone)) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
            fired = true;
            StartCoroutine(Encounter());
        }

        IEnumerator Encounter()
        {
            var gm = GameManager.Instance;
            var cam = ThirdPersonCamera.Instance;
            var player = PlayerController.Instance;
            gm.BeginCutscene();
            if (entranceDoor) entranceDoor.Close(true);
            AudioManager.Instance.FadeOutMusic(1f);
            yield return new WaitForSeconds(0.6f);

            Vector3 face = boss.transform.position + Vector3.up * 2.2f;
            Vector3 front = boss.transform.position + boss.transform.forward * 5.5f + Vector3.up * 2.2f;
            Vector3 start = cameraStart ? cameraStart.position : cam.transform.position;
            StartCoroutine(boss.Intro());
            yield return cam.Shot(start, front, boss.transform.position + Vector3.up * 0.5f, face, 2.2f);
            if (HUDManager.Instance) HUDManager.Instance.ShowAreaTitle("Guardian of the Eternal Heart", bossName);
            yield return cam.Shot(front, front + boss.transform.forward * 1.5f - Vector3.up * 0.3f, face, face, 1.8f);

            // back to the player
            Vector3 behindPlayer = player.transform.position - player.transform.forward * 4.5f + Vector3.up * 2.3f;
            player.FaceTowards(boss.transform.position);
            yield return cam.Shot(cam.transform.position, behindPlayer, face, player.transform.position + Vector3.up * 1.6f + player.transform.forward * 3f, 0.9f);
            cam.SnapBehindTarget();
            cam.EndCinematic();

            gm.EndCutscene();
            gm.SetObjective("Defeat the Joker Guardian");
            if (HUDManager.Instance) HUDManager.Instance.ShowBoss(bossName);
            AudioManager.Instance.PlayMusic("Boss", 0.5f);
            boss.Activate();
        }
    }
}
