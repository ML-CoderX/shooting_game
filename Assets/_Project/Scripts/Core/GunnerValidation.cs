using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NeonSiege {
 // Opt-in behavioral regression test: -siegeGunnerQA.
 public sealed class GunnerValidation : MonoBehaviour {
  Bootstrap boot;
  Enemy gunner;
  readonly List<string> results = new List<string>();
  bool passed = true;
  int shots, backwardShots, rearOrigins, blockedShots;
  public void Initialize(Bootstrap owner) { boot = owner; StartCoroutine(Run()); }
  void Check(bool value, string detail) { passed &= value; results.Add((value ? "PASS " : "FAIL ") + detail); }
  void MovePlayer(Vector3 point) {
   boot.Player.Controller.enabled = false;
   boot.Player.transform.position = point;
   boot.Player.Controller.enabled = true;
  }
  Enemy Spawn(EnemyKind kind, Vector3 point) {
   boot.Enemies.Clear();
   if (!boot.Enemies.Spawn(kind, 1, point)) return null;
   foreach (var enemy in boot.Enemies.Pool) if (enemy.gameObject.activeSelf) return enemy;
   return null;
  }
  void ObserveShot(Vector3 origin, Vector3 direction) {
   shots++;
   Vector3 flat = direction; flat.y = 0;
   if (Vector3.Dot(gunner.transform.forward, flat.normalized) < .985f) backwardShots++;
   if (Vector3.Dot(origin - gunner.transform.position, gunner.transform.forward) < .4f) rearOrigins++;
   if (Physics.Linecast(origin, boot.Player.transform.position + Vector3.up, 1, QueryTriggerInteraction.Ignore)) blockedShots++;
  }
  IEnumerator Run() {
   yield return new WaitForSecondsRealtime(1);
   boot.Player.GodMode = true; boot.Session.StartRun(); boot.Waves.Stop();
   MovePlayer(Vector3.zero); gunner = Spawn(EnemyKind.Gunner, new Vector3(0, 0, 25));
   Check(gunner, "Gunner spawns on a valid approach path");
   if (gunner) {
    boot.Enemies.Projectiles.Fired += ObserveShot;
    gunner.transform.rotation = Quaternion.identity; // Deliberately start facing away.
    Vector3 start = gunner.transform.position;
    yield return new WaitForSeconds(4);
    Check(Vector3.Distance(gunner.transform.position, boot.Player.transform.position) < 20 && Vector3.Distance(start, gunner.transform.position) > 5, "Distant gunner advances toward the player");
    yield return new WaitForSeconds(4);
    float distance = Vector3.Distance(gunner.transform.position, boot.Player.transform.position);
    Check(distance > 7 && distance < 11.5f, $"Gunner reaches combat range ({distance:F2}m)");
    start = gunner.transform.position;
    yield return new WaitForSeconds(1.2f);
    Check(Vector3.Distance(start, gunner.transform.position) > .5f, "Gunner keeps moving while strafing at combat range");
    boot.Player.LookAtPoint(gunner.transform.position + Vector3.up);
    yield return new WaitForSeconds(.1f);
    ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "../gunner-facing.png"));
    yield return new WaitForSeconds(.4f);
    int before = shots;
    // Keep the body pointed away long enough for the normal attack cooldown
    // to expire. No shot may bypass the turn-to-face requirement.
    float end = Time.time + 2.3f;
    while (Time.time < end) {
     Vector3 away = gunner.transform.position - boot.Player.transform.position; away.y = 0;
     gunner.transform.rotation = Quaternion.LookRotation(away);
     yield return null;
    }
    Check(shots == before, "Ready gunner cannot fire through its back while facing away");
    yield return new WaitForSeconds(1);
    Check(shots > before, "Gunner turns back toward the player and resumes firing");
    before = shots; MovePlayer(new Vector3(0, 0, 20));
    yield return new WaitForSeconds(3);
    Check(shots > before, "Gunner reacquires a player who crosses behind it");
    Check(backwardShots == 0 && rearOrigins == 0, $"All {shots} observed shots face the target and originate in front of the robot");

    MovePlayer(new Vector3(12, 0, 15)); gunner = Spawn(EnemyKind.Gunner, new Vector3(12, 0, 4));
    Check(gunner, "Gunner spawns for cover-pursuit check");
    if (gunner) {
     start = gunner.transform.position;
     yield return new WaitForSeconds(5);
     Check(Vector3.Distance(start, gunner.transform.position) > 3, "Blocked gunner pursues around cover instead of stopping at firing distance");
     Check(blockedShots == 0, "Gunner never fires through solid cover");
    }
    boot.Enemies.Projectiles.Fired -= ObserveShot;
    var melee = Spawn(EnemyKind.Grunt, new Vector3(0, 0, 8));
    Check(melee && melee.Agent.updateRotation && Mathf.Approximately(melee.Agent.stoppingDistance, 1.2f), "Pool reuse restores normal melee navigation rotation");
    gunner = Spawn(EnemyKind.Gunner, new Vector3(0, 0, 8));
    Check(gunner && !gunner.Agent.updateRotation && gunner.Agent.stoppingDistance < .5f, "Pool reuse restores gunner aiming and strafe settings");
   }
   boot.Session.Menu();
   File.WriteAllLines(Path.Combine(Application.dataPath, "../gunner-validation.txt"), results);
   Debug.Log(passed ? "GUNNER_QA_PASS" : "GUNNER_QA_FAIL");
   Application.Quit(passed ? 0 : 1);
  }
 }
}
