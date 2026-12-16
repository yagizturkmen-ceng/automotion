using System;

namespace AutoMotion.Models;

public enum ThrowToyKind
{
    Ball,
    Cone
}

/// <summary>
/// Masaüstüne fırlatılan oyuncak (top ya da trafik konisi). Araçlarla aynı ölçekte
/// (60 FPS karesi başına piksel) yerçekimi, sekme ve sürtünmeyle hareket eder; araç çarpınca
/// momentum aktarılır. Top hafif ve zıplak, koni ağır ve sürtünmesi yüksek.
/// </summary>
public sealed class ThrowToy
{
    /// <summary>Araç fiziğiyle aynı yerçekimi (bkz. Vehicle güncellemesindeki gravity).</summary>
    public const double Gravity = 0.4;
    public const double MaxThrowSpeed = 28;
    public const double LifetimeFrames = 60 * 45;
    private const double FadeFrames = 120;

    public ThrowToyKind Kind { get; }
    public double X { get; set; }
    public double Y { get; set; }
    public double VelocityX { get; set; }
    public double VelocityY { get; set; }
    /// <summary>Görsel dönüş açısı (derece): top yuvarlandıkça döner, koni havada takla atar.</summary>
    public double Angle { get; private set; }
    public double AgeFrames { get; private set; }
    public bool IsHeld { get; set; }
    public bool OnGround { get; private set; }
    private double kickCooldown;

    public ThrowToy(ThrowToyKind kind, double x, double y)
    {
        Kind = kind;
        X = x;
        Y = y;
    }

    public double Radius => Kind == ThrowToyKind.Ball ? 11 : 13;
    public double Mass => Kind == ThrowToyKind.Ball ? 0.35 : 1.4;
    /// <summary>Sekme katsayısı (çarpma sonrası hızın korunan oranı).</summary>
    public double Bounce => Kind == ThrowToyKind.Ball ? 0.68 : 0.22;
    private double GroundFriction => Kind == ThrowToyKind.Ball ? 0.985 : 0.88;

    public bool Expired => AgeFrames >= LifetimeFrames;
    public double Opacity => Math.Clamp((LifetimeFrames - AgeFrames) / FadeFrames, 0, 1);

    public void Step(double dt, double width, double floorY)
    {
        if (IsHeld || double.IsNaN(dt) || dt <= 0) return;
        AgeFrames += dt;
        kickCooldown = Math.Max(0, kickCooldown - dt);

        VelocityY += Gravity * dt;
        X += VelocityX * dt;
        Y += VelocityY * dt;

        double r = Radius;
        if (X < r) { X = r; VelocityX = Math.Abs(VelocityX) * Bounce; }
        else if (width > 2 * r && X > width - r) { X = width - r; VelocityX = -Math.Abs(VelocityX) * Bounce; }
        if (Y < r) { Y = r; VelocityY = Math.Abs(VelocityY) * Bounce; }

        OnGround = Y >= floorY - r;
        if (OnGround)
        {
            Y = floorY - r;
            // Küçük sekmeler sönümlenir; yoksa top yerde sonsuza dek titrer.
            VelocityY = VelocityY > 1.2 ? -VelocityY * Bounce : 0;
            VelocityX *= Math.Pow(GroundFriction, dt);
            if (Math.Abs(VelocityX) < 0.03) VelocityX = 0;
        }
        else
        {
            VelocityX *= Math.Pow(0.998, dt); // hava direnci
        }

        if (Kind == ThrowToyKind.Ball)
            Angle += VelocityX * dt / r * (180 / Math.PI); // kaymadan yuvarlanma
        else if (OnGround)
            Angle *= Math.Pow(0.8, dt); // koni tabanı üstüne oturur
        else
            Angle += VelocityX * dt * 3;
        Angle %= 360;
    }

    /// <summary>Fareyle tutulup bırakılınca sürükleme hızıyla fırlar.</summary>
    public void Release(double velocityX, double velocityY)
    {
        IsHeld = false;
        VelocityX = Math.Clamp(velocityX, -MaxThrowSpeed, MaxThrowSpeed);
        VelocityY = Math.Clamp(velocityY, -MaxThrowSpeed, MaxThrowSpeed);
    }

    /// <summary>
    /// Araç oyuncağa değerse yatay eksende esnek çarpışma (sekme katsayısıyla) uygular ve
    /// oyuncağı biraz havaya kaldırır. Aynı temas üst üste sayılmasın diye kısa bekleme vardır.
    /// </summary>
    public bool TryKick(double vehicleX, double vehicleY, double halfWidth, double halfHeight, double vehicleVelocityX, double vehicleMass)
    {
        if (IsHeld || kickCooldown > 0) return false;
        double r = Radius;
        if (Math.Abs(X - vehicleX) > halfWidth + r || Math.Abs(Y - vehicleY) > halfHeight + r) return false;

        double dir = Math.Sign(X - vehicleX);
        if (dir == 0) dir = vehicleVelocityX >= 0 ? 1 : -1;

        double m1 = Math.Max(0.1, vehicleMass), m2 = Mass, e = Bounce;
        double v = ((m2 - e * m1) * VelocityX + (1 + e) * m1 * vehicleVelocityX) / (m1 + m2);
        // Araç dururken ya da ters yöne giderken değse bile oyuncak aracın içinden geçmez, itilir.
        if (Math.Sign(v) != dir || Math.Abs(v) < 1.5) v = dir * Math.Max(Math.Abs(v), 1.5);

        VelocityX = Math.Clamp(v, -MaxThrowSpeed, MaxThrowSpeed);
        VelocityY = Math.Min(VelocityY, -Math.Min(6, 1 + Math.Abs(VelocityX) * 0.35 / Mass));
        X = vehicleX + dir * (halfWidth + r + 1);
        kickCooldown = 20;
        return true;
    }
}
