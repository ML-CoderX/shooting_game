using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace NeonSiege {
 // Opt-in executable QA: launch with -siegeQA. Never runs during normal play.
 public sealed class CombatValidation : MonoBehaviour {
  Bootstrap boot;readonly List<string> results=new List<string>();bool passed=true;
  public void Initialize(Bootstrap owner){boot=owner;StartCoroutine(Run());}
  void Check(bool value,string name){passed&=value;results.Add((value?"PASS ":"FAIL ")+name);}
  Enemy Target(Vector3 point){boot.Enemies.Spawn(EnemyKind.Grunt,1,point);foreach(var e in boot.Enemies.Pool)if(e.gameObject.activeSelf&&Vector3.Distance(e.transform.position,point)<2){e.Agent.isStopped=true;return e;}return null;}
  IEnumerator Press(Gamepad pad,GamepadButton button){InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));yield return new WaitForSecondsRealtime(.15f);InputSystem.QueueStateEvent(pad,new GamepadState());yield return new WaitForSecondsRealtime(.15f);}
  IEnumerator CapturePose(string name) {
   var cameraObject=new GameObject("Pose QA camera");var camera=cameraObject.AddComponent<Camera>();
   camera.transform.position=boot.Player.transform.TransformPoint(new Vector3(2.6f,1.8f,2.7f));
   camera.transform.LookAt(boot.Player.transform.position+Vector3.up*1.15f);camera.fieldOfView=38;
   var target=new RenderTexture(960,960,24);target.Create();camera.targetTexture=target;
   yield return new WaitForEndOfFrame();
   var previous=RenderTexture.active;RenderTexture.active=target;var pixels=new Texture2D(960,960,TextureFormat.RGB24,false);
   pixels.ReadPixels(new Rect(0,0,960,960),0,0);pixels.Apply();RenderTexture.active=previous;
   File.WriteAllBytes(Path.Combine(Application.dataPath,"../pose-"+name+".png"),pixels.EncodeToPNG());
   camera.targetTexture=null;target.Release();Destroy(target);Destroy(pixels);Destroy(cameraObject);
  }
  IEnumerator VerifyPose(Animator animator) {
   var pose=boot.Weapons.Pose;var pad=InputSystem.AddDevice<Gamepad>();
   boot.Player.LookAtPoint(new Vector3(0,1.6f,20));yield return new WaitForSecondsRealtime(.4f);
   float restingHeight=animator.GetBoneTransform(HumanBodyBones.RightHand).position.y;
   yield return CapturePose("rest");yield return new WaitForSecondsRealtime(.3f);int shots=boot.Weapons.ShotsFired;
   Check(!boot.Weapons.TryFire()&&boot.Weapons.ShotsFired==shots&&!pose.Ready,"First shot waits for the arm to raise");
   InputSystem.QueueStateEvent(pad,new GamepadState{rightTrigger=1});yield return new WaitForSecondsRealtime(.04f);
   InputSystem.QueueStateEvent(pad,new GamepadState());yield return new WaitForSecondsRealtime(.23f);
   Check(boot.Weapons.ShotsFired==shots+1,"A short fire tap is buffered and fires exactly once after raising");
   float raisedHeight=animator.GetBoneTransform(HumanBodyBones.RightHand).position.y;
   Check(raisedHeight-restingHeight>.25f,$"Weapon hand rises visibly ({raisedHeight-restingHeight:F2}m)");
   Check(Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightHand).position,pose.RightGrip)<.035f&&Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position,pose.LeftGrip)<.035f,"Both hands remain on the weapon grips");
   InputSystem.QueueStateEvent(pad,new GamepadState{leftTrigger=1});yield return new WaitForSecondsRealtime(.25f);
   yield return CapturePose("aim");yield return new WaitForSecondsRealtime(.3f);
   Check(boot.Weapons.TryFire()&&pose.RecoilAmount>.2f,"Firing kicks the weapon and arms back");yield return null;yield return CapturePose("recoil");
   boot.Session.Pause();float frozenRaise=pose.RaiseAmount,frozenRecoil=pose.RecoilAmount;
   yield return new WaitForSecondsRealtime(.2f);Check(pose.RaiseAmount==frozenRaise&&pose.RecoilAmount==frozenRecoil,"Pause freezes the weapon animation");boot.Session.Resume();
   yield return new WaitForSecondsRealtime(.3f);Check(pose.RecoilAmount<.01f,"Recoil settles between shots");
   boot.Weapons.Reload();yield return new WaitForSecondsRealtime(.4f);yield return CapturePose("reload");
   Check(pose.RaiseAmount<.1f,"Reload lowers and tilts the weapon");
   yield return new WaitForSecondsRealtime(boot.Weapons.Current.ReloadTime);
   Check(pose.Ready,"Held aim raises the weapon again after reload");
   InputSystem.QueueStateEvent(pad,new GamepadState());yield return new WaitForSecondsRealtime(1.1f);
   Check(pose.RaiseAmount==0,"Weapon returns to rest after releasing aim/fire");
   InputSystem.RemoveDevice(pad);
  }
  IEnumerator Run(){yield return new WaitForSecondsRealtime(1);boot.Player.GodMode=true;boot.Session.StartRun();boot.Waves.Stop();boot.Enemies.Clear();yield return new WaitForSecondsRealtime(.3f);var heroAnimator=boot.Player.Visual.GetComponentInChildren<Animator>();float headHeight=heroAnimator.GetBoneTransform(HumanBodyBones.Head).position.y-boot.Player.transform.position.y;float footHeight=heroAnimator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y-boot.Player.transform.position.y;Check(headHeight>1.5f&&footHeight>-.1f&&footHeight<.4f,$"Humanoid pose stays above floor (head {headHeight:F2}m, foot {footHeight:F2}m)");ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath,"../gameplay.png"));
   yield return VerifyPose(heroAnimator);var aimPad=InputSystem.AddDevice<Gamepad>();InputSystem.QueueStateEvent(aimPad,new GamepadState{leftTrigger=1});
   for(int slot=0;slot<5;slot++){boot.Enemies.Clear();var target=Target(new Vector3(0,0,8));Check(target!=null,"Spawn target for weapon "+slot);if(!target)continue;boot.Weapons.Switch(slot);boot.Player.LookAtPoint(target.transform.position+Vector3.up*1.1f);yield return new WaitForSecondsRealtime(.3f);float hp=target.Health;int ammo=boot.Weapons.Ammo;bool shot=boot.Weapons.TryFire();yield return new WaitForSecondsRealtime(slot==4?2.3f:.1f);Check(shot&&target.Health<hp&&boot.Weapons.Ammo==ammo-1,"Weapon "+slot+" damages target and consumes one round");boot.Weapons.Reload();yield return new WaitForSecondsRealtime(boot.Weapons.Current.ReloadTime+.3f);Check(boot.Weapons.Ammo==boot.Weapons.Current.Magazine,"Weapon "+slot+" reload completes");}
   boot.Enemies.Clear();var front=Target(new Vector3(0,0,8));var back=Target(new Vector3(0,0,12));boot.Weapons.Switch(2);boot.Player.LookAtPoint(front.transform.position+Vector3.up*1.1f);yield return new WaitForSecondsRealtime(.3f);boot.Weapons.TryFire();yield return new WaitForSecondsRealtime(.15f);Check(front.Health<=0&&back.Health<=0,"Sniper pierces two enemies");
   boot.Enemies.Clear();boot.Player.Controller.enabled=false;boot.Player.transform.position=new Vector3(12,0,4);boot.Player.Controller.enabled=true;var covered=Target(new Vector3(12,0,15));boot.Player.LookAtPoint(covered.transform.position+Vector3.up);boot.Weapons.Switch(0);yield return new WaitForSecondsRealtime(.3f);boot.Weapons.TryFire();yield return new WaitForSecondsRealtime(.1f);Check(covered.Health==covered.MaxHealth,"Cover blocks hitscan damage");
   InputSystem.RemoveDevice(aimPad);boot.Enemies.Clear();boot.Player.ResetRun();var pad=InputSystem.AddDevice<Gamepad>();Vector3 origin=boot.Player.transform.position;InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=Vector2.up});yield return new WaitForSecondsRealtime(.4f);InputSystem.QueueStateEvent(pad,new GamepadState());Check(Vector3.Distance(origin,boot.Player.transform.position)>1,"Simulated gamepad movement");yield return null;InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.South));yield return new WaitForSecondsRealtime(.12f);Check(boot.Player.DashReady<.2f,"Simulated gamepad dash");InputSystem.RemoveDevice(pad);
   var inputA=new PlayerInput();inputA.Dash.ApplyBindingOverride(0,"<Keyboard>/f");string bindingJson=inputA.Asset.SaveBindingOverridesAsJson();var inputB=new PlayerInput();inputB.Asset.LoadBindingOverridesFromJson(bindingJson);Check(inputB.Dash.bindings[0].effectivePath=="<Keyboard>/f","Rebinding survives a fresh input instance");inputA.Dispose();inputB.Dispose();var original=SaveStore.Load();var fixture=new SaveData{HighScore=12345,Fov=77,Fps=144};SaveStore.Save(fixture);var loaded=SaveStore.Load();Check(loaded.HighScore==12345&&loaded.Fov==77&&loaded.Fps==144,"JSON disk save/load round trip");SaveStore.Save(original);
   var avatar=ArtLibrary.Load().Operator.GetComponent<Animator>()?.avatar;Check(avatar&&avatar.isValid&&avatar.isHuman,"Valid humanoid operator avatar");Check(boot.Audio.Sfx.outputAudioMixerGroup&&boot.Audio.Music.outputAudioMixerGroup,"Audio mixer groups routed");Check(LightmapSettings.lightmaps.Length>0&&LightmapSettings.lightProbes!=null,"Baked lighting and probes loaded");
   boot.Session.Menu();var menuPad=InputSystem.AddDevice<Gamepad>();yield return Press(menuPad,GamepadButton.South);Check(boot.Session.State==RunState.Playing,"Gamepad submits main-menu Deploy button");yield return Press(menuPad,GamepadButton.Start);Check(boot.Session.State==RunState.Paused,"Gamepad opens pause menu");yield return Press(menuPad,GamepadButton.DpadDown);yield return Press(menuPad,GamepadButton.South);Check(boot.Session.CaptureInput,"Gamepad navigates to Settings");ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath,"../settings.png"));yield return new WaitForSecondsRealtime(.3f);InputSystem.RemoveDevice(menuPad);
   var beforeEndScreens=SaveStore.Load();var restartPad=InputSystem.AddDevice<Gamepad>();
   boot.Session.End(false);yield return Press(restartPad,GamepadButton.South);Check(boot.Session.State==RunState.Playing&&boot.Waves.Wave==1&&boot.Session.Kills==0,"Gamepad redeploys from defeat with a fresh run");
   boot.Session.End(true);yield return Press(restartPad,GamepadButton.South);Check(boot.Session.State==RunState.Playing&&boot.Waves.Wave==1&&boot.Player.Health==boot.Player.MaxHealth,"Gamepad redeploys from victory with restored health");
   InputSystem.RemoveDevice(restartPad);SaveStore.Save(beforeEndScreens);boot.Session.Save.HighScore=beforeEndScreens.HighScore;
   boot.Session.Menu();yield return new WaitForSecondsRealtime(.3f);ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath,"../menu.png"));yield return new WaitForSecondsRealtime(.5f);Screen.SetResolution(2560,1080,FullScreenMode.Windowed);yield return new WaitForSecondsRealtime(1);results.Add($"INFO Ultrawide capture resolution: {Screen.width}x{Screen.height}");ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath,"../ultrawide.png"));yield return new WaitForSecondsRealtime(.5f);File.WriteAllLines(Path.Combine(Application.dataPath,"../combat-validation.txt"),results);Debug.Log(passed?"COMBAT_QA_PASS":"COMBAT_QA_FAIL");Application.Quit(passed?0:1);
  }
 }
}

