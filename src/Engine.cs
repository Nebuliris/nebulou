using System;
using System.Collections.Generic;

public enum Pose { Sit, Walk, Roll, Hold, Dizzy, Sleep }

public struct PetInput
{
    public double X, Y, Wheel;
    public bool Down;
    public int Clicks;
    public double Left, Top, Right, Bottom; // écran où se trouve la souris
}

// Comportement de l'animal, sans aucun appel à Windows. X, Y = point au sol, en pixels.
public class Engine
{
    public const double Grip = 114;      // hauteur des pattes quand il s'accroche
    public const double DizzyTime = 3.4;

    public Pose Pose = Pose.Sit;
    public double X, Y, Time, Phase, RollAngle, Swing, SwatLeft, DizzyLeft, SleepFor;
    public int Facing = 1;
    public double AimX, AimY;            // souris dans le repère de l'animal
    public Action<string> Sound;

    bool started, walking, wasDown, holding;
    double lastX, lastY, downX, downY, idle, rollSpeed, rollLeft, swingSpeed;
    double travel; int side = -1;
    readonly Queue<double> turns = new Queue<double>();

    void Play(string s) { if (Sound != null) Sound(s); }

    public void Step(double dt, PetInput i, double scale, Settings o)
    {
        if (!started)
        {
            started = true; lastX = i.X; lastY = i.Y; X = i.X - 55 * scale; Y = i.Y + 40 * scale;
        }
        Time += dt;
        double dx = i.X - lastX, dy = i.Y - lastY;
        lastX = i.X; lastY = i.Y;
        bool active = dx != 0 || dy != 0 || i.Down || i.Clicks > 0 || i.Wheel != 0;
        idle = active ? 0 : idle + dt;

        // Secousse : six demi-tours amples en une seconde
        if (dx != 0)
        {
            if (Math.Sign(dx) != Math.Sign(travel))
            {
                if (Math.Abs(travel) > 50) turns.Enqueue(Time);
                travel = 0;
            }
            travel += dx;
        }
        while (turns.Count > 0 && Time - turns.Peek() > 1) turns.Dequeue();
        if (o.Dizzy && DizzyLeft <= 0 && !i.Down && turns.Count >= 6)
        {
            DizzyLeft = DizzyTime; turns.Clear(); Play("dizzy");
        }
        DizzyLeft = Math.Max(0, DizzyLeft - dt);

        if (i.Down && !wasDown) { downX = i.X; downY = i.Y; }
        wasDown = i.Down;
        bool canHold = o.Hold && i.Down && DizzyLeft <= 0;
        if (canHold && !holding && Math.Abs(i.X - downX) + Math.Abs(i.Y - downY) > 12) holding = true;
        if (!canHold) holding = false;

        if (i.Clicks > 0 && o.Swat && DizzyLeft <= 0) { SwatLeft = 0.3; Play("swat"); }
        SwatLeft = Math.Max(0, SwatLeft - dt);

        if (i.Wheel != 0 && o.Roll)
        {
            rollLeft = 0.6;
            rollSpeed = Math.Max(-900, Math.Min(900, rollSpeed - i.Wheel * 260));
        }
        rollLeft = Math.Max(0, rollLeft - dt);
        rollSpeed *= Math.Exp(-2.5 * dt);
        RollAngle = rollLeft > 0 ? RollAngle + rollSpeed * dt : 0;
        if (rollLeft <= 0) rollSpeed = 0;

        swingSpeed += (-Swing * 90 - swingSpeed * 7) * dt + Math.Max(-60, Math.Min(60, dx)) * 3;
        Swing = Math.Max(-65, Math.Min(65, Swing + swingSpeed * dt));

        if (DizzyLeft > 0) { SetPose(Pose.Dizzy); walking = false; }
        else if (holding)
        {
            SetPose(Pose.Hold); X = i.X; Y = i.Y + Grip * scale; walking = false;
        }
        else
        {
            Follow(dt, i, scale);
            if (rollLeft > 0) SetPose(Pose.Roll);
            else if (walking) SetPose(Pose.Walk);
            else if (o.Sleep && idle > 8) SetPose(Pose.Sleep);
            else SetPose(Pose.Sit);
        }
        SleepFor = Pose == Pose.Sleep ? SleepFor + dt : 0;
        AimX = (i.X - X) / scale * Facing;
        AimY = (i.Y - Y) / scale;
    }

    void SetPose(Pose p)
    {
        if (p == Pose) return;
        if (p == Pose.Sleep) Play("purr");
        else if (Pose == Pose.Sleep) Play("meow");
        Pose = p;
    }

    void Follow(double dt, PetInput i, double s)
    {
        if (Math.Abs(X - i.X) > 15 * s) side = X < i.X ? -1 : 1;
        double tx = i.X + side * 55 * s;
        if (tx < i.Left + 35 * s) { side = 1; tx = i.X + 55 * s; }
        if (tx > i.Right - 35 * s) { side = -1; tx = i.X - 55 * s; }
        double ty = Math.Max(i.Top + 100 * s, Math.Min(i.Bottom - 4 * s, i.Y + 40 * s));
        double dx = tx - X, dy = ty - Y, d = Math.Sqrt(dx * dx + dy * dy);
        if (d > 30 * s) walking = true;
        if (d < 3 * s) walking = false;
        if (walking)
        {
            double step = Math.Min(d, Math.Max(90 * s, d * 7) * dt);
            X += dx / d * step; Y += dy / d * step;
            Phase += Math.Min(step / s * 0.11, 20 * dt);
            if (Math.Abs(dx) > 6 * s) Facing = dx > 0 ? 1 : -1;
        }
        else Facing = -side;
    }
}
