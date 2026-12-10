using UnityEngine;
using UnityEngine.InputSystem;

public class inputButton
{
    public bool held;           //ボタンが押されている間 true
    public bool pressed;        //押したフレームだけ true
    public bool released;       //離したフレームだけ true
    public double pressDsp;     //最後に押した時刻
    public double releaseDsp;   //最後に話した時刻

    public inputButton()
    {
        pressDsp = double.NegativeInfinity;
        releaseDsp = double.NegativeInfinity;
    }

    //毎フレーム1回現在の押下状態を渡して更新する
    public void Tick(double nowDsp, bool down)
    {
        pressed = down && !held;
        released = !down && held;

        if (pressed) pressDsp = nowDsp;
        if (released) releaseDsp = nowDsp;

        held = down;
    }

    public void SyncHeld(bool down)
    {
        held = down;
        pressed = false;
        released = false;
    }
}

//すべての入力をここで読む 他のスクリプトはここを見る
[DefaultExecutionOrder(-10)]
public class playerInput : MonoBehaviour
{
    public inputButton attack = new inputButton();  //主攻撃 左クリック／R1／(Enter)
    public inputButton sub = new inputButton();     //サブ入力 右クリック／L1
    public inputButton guard = new inputButton();   //ガード C／R2
    public inputButton parry = new inputButton();   //パリィ F／L2
    public inputButton lockOn = new inputButton();  //ロックオン T／ミドルクリック／右スティック押し込み

    private bool inputBlocked;
    private bool syncHeldNextTick;
    public bool isBlocked => inputBlocked;
    public void SetInputBlocked(bool blocked)
    {
        if (inputBlocked == blocked) return;
        inputBlocked = blocked;
        if (!blocked) syncHeldNextTick = true;
    }

    private void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;
        double now = AudioSettings.dspTime;

        if (inputBlocked)
        {
            attack.Tick(now, false);
            sub.Tick(now, false);
            guard.Tick(now, false);
            parry.Tick(now, false);
            lockOn.Tick(now, false);
            return;
        }

        bool atkDown = (mouse != null && mouse.leftButton.isPressed) || (pad != null && pad.rightShoulder.isPressed) || (kb != null && kb.enterKey.isPressed);
        bool subDown = (mouse != null && mouse.rightButton.isPressed) || (pad != null && pad.leftShoulder.isPressed);
        bool grdDown = (kb != null && kb.cKey.isPressed) || (pad != null && pad.rightTrigger.isPressed);
        bool pryDown = (kb != null && kb.fKey.isPressed) || (pad != null && pad.leftTrigger.isPressed);
        bool lckDown = (kb != null && kb.tKey.isPressed) || (mouse != null && mouse.middleButton.isPressed) || (pad != null && pad.rightStickButton.isPressed);

        if (syncHeldNextTick)
        {
            syncHeldNextTick = false;
            attack.SyncHeld(atkDown);
            sub.SyncHeld(subDown);
            guard.SyncHeld(grdDown);
            parry.SyncHeld(pryDown);
            lockOn.SyncHeld(lckDown);
            return;
        }

        attack.Tick(now, atkDown);
        sub.Tick(now, subDown);
        guard.Tick(now, grdDown);
        parry.Tick(now, pryDown);
        lockOn.Tick(now, lckDown);
    }
}
