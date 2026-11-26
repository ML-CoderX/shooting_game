using UnityEngine;

namespace NeonSiege {
 // Runs after the locomotion Animator and camera, keeping the hands on the moving grips.
 [DefaultExecutionOrder(100)]
 public sealed class WeaponPose : MonoBehaviour {
  Operator owner;
  WeaponSystem weapons;
  Transform mount, rightUpper, rightLower, rightHand, leftUpper, leftLower, leftHand;
  float raised, hold, kick;
  public bool Ready => raised >= .92f;
  public float RaiseAmount => raised;
  public float RecoilAmount => kick;
  public Vector3 RightGrip => mount.TransformPoint(new Vector3(0, -.14f, -.08f));
  public Vector3 LeftGrip => mount.TransformPoint(new Vector3(-.1f, -.08f, .1f));
  public Vector3 Muzzle => mount.TransformPoint(Vector3.forward * BarrelLength);
  float BarrelLength => weapons.Slot == 2 ? .91f : weapons.Slot == 3 ? .37f : .59f;

  public void Initialize(Operator player, WeaponSystem system, Transform weaponMount) {
   owner = player; weapons = system; mount = weaponMount;
   var animator = player.Visual.GetComponentInChildren<Animator>();
   if (!animator || !animator.isHuman) return;
   rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
   rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
   rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
   leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
   leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
   leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
  }

  public void Raise() { hold = .7f; }
  public void Shot(float strength) { Raise(); kick = Mathf.Min(1.4f, kick + .55f + strength * .22f); }
  public void ResetPose() { raised = hold = kick = 0; }

  void LateUpdate() {
   if (!mount || !owner.Active || Time.deltaTime <= 0) return;
   // Avoid skipping the entire raise or recoil during a loading hitch.
   float dt = Mathf.Min(Time.deltaTime, .05f);
   hold = Mathf.Max(0, hold - dt);
   bool reload = weapons.ReloadRemaining > 0;
   bool aiming = !reload && (hold > 0 || owner.Input.Aim.IsPressed() || owner.Input.Fire.IsPressed());
   raised = Mathf.MoveTowards(raised, aiming ? 1 : 0, dt / (aiming ? .16f : .28f));
   kick = Mathf.MoveTowards(kick, 0, dt * 7);
   float blend = Mathf.SmoothStep(0, 1, raised);
   Vector3 forward = owner.Visual.InverseTransformDirection(owner.View.transform.forward);
   float pitch = -Mathf.Asin(Mathf.Clamp(forward.y, -1, 1)) * Mathf.Rad2Deg;
   var aimRotation = Quaternion.Euler(pitch - kick * 7, 0, -kick * 2);
   var aimPosition = new Vector3(.2f, 1.43f, .02f) + aimRotation * new Vector3(0, 0, .27f - kick * .045f);
   // A visible magazine-check tilt accompanies the existing reload clip.
   float reloadTilt = reload ? Mathf.Sin(Mathf.Clamp01(weapons.ReloadRemaining / weapons.Current.ReloadTime) * Mathf.PI) : 0;
   mount.localPosition = Vector3.Lerp(new Vector3(.38f, 1.04f, .27f), aimPosition, blend);
   mount.localRotation = Quaternion.Slerp(Quaternion.Euler(38, -reloadTilt * 15, -8 - reloadTilt * 24), aimRotation, blend);
   SolveArm(rightUpper, rightLower, rightHand, RightGrip, owner.Visual.TransformPoint(new Vector3(.85f, .98f, .06f)));
   if (leftHand) SolveArm(leftUpper, leftLower, leftHand, Vector3.Lerp(leftHand.position, LeftGrip, blend), owner.Visual.TransformPoint(new Vector3(-.65f, .98f, .16f)));
  }

  static void SolveArm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 elbowHint) {
   if (!upper || !lower || !hand) return;
   Vector3 shoulder = upper.position;
   float a = Vector3.Distance(shoulder, lower.position), b = Vector3.Distance(lower.position, hand.position);
   Vector3 direction = (target - shoulder).normalized;
   float distance = Mathf.Clamp(Vector3.Distance(shoulder, target), Mathf.Abs(a - b) + .001f, a + b - .001f);
   Vector3 bend = Vector3.ProjectOnPlane(elbowHint - shoulder, direction).normalized;
   float along = (a * a - b * b + distance * distance) / (2 * distance);
   Vector3 elbow = shoulder + direction * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
   upper.rotation = Quaternion.FromToRotation(lower.position - shoulder, elbow - shoulder) * upper.rotation;
   lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, target - lower.position) * lower.rotation;
  }
 }
}
