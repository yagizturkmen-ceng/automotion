using System;
using AutoMotion.Utilities;

namespace AutoMotion.Models
{
    /// <summary>Fareyle dokunulan bölge: burun, arka ya da gövdenin ortası/tavanı.</summary>
    public enum PokeZone { Front, Rear, Roof }

    /// <summary>
    /// Gövde hareketlerinin daha belirgin ve gerçekçi görünmesi için ek görsel katman:
    /// yaylı yunuslama (pitch), yol titreşimi, elde taşınırken sarkaç gibi sallanma ve tekerlek
    /// sarkması, basılı tutunca çökme, dokunulan bölgeye göre tepki, imleci merak etme ve
    /// sallanınca baş dönmesi. Hepsi yalnızca çizimi etkiler; dürtme dışında fiziğe dokunmaz.
    /// </summary>
    public partial class Vehicle
    {
        /// <summary>Ekranda burnun aşağı inmesi için gereken açı işareti. Görsel sola bakar,
        /// sağa giderken aynalanır; dönüş aynalamadan sonra uygulandığı için işaret yöne bağlıdır.</summary>
        internal double NoseDownSign => FacingLeft ? -1.0 : 1.0;

        /// <summary>Gövdeye uygulanan toplam görsel eğim (derece): yaylı yunuslama, sarkaç
        /// sallanması, merak eğilmesi ve baş dönmesi sallantısı.</summary>
        public double VisualTilt => BodyPitch + DragSwing + CuriousLean + DizzyWobble;

        /// <summary>DriveTilt hedefini yay ile izleyen yunuslama: kalkışta arkaya çöker, durunca
        /// öne dalıp bir iki kez sallanarak dengelenir.</summary>
        public double BodyPitch { get; private set; }
        private double pitchVelocity;

        /// <summary>Elde taşınırken sarkaç gibi sallanma açısı (derece).</summary>
        public double DragSwing { get; private set; }
        private double swingVelocity;
        private double lastDragX = double.NaN;

        /// <summary>Araç havaya kaldırılınca tekerleklerin süspansiyonla aşağı sarkması (piksel).</summary>
        public double WheelDrop { get; private set; }
        private double wheelDropVelocity;

        /// <summary>Hareket halinde yoldan gelen ince titreşim (piksel, yalnızca gövde).</summary>
        public double RoadRumbleOffset { get; private set; }
        private double rumblePhase;

        /// <summary>Basılı tutulunca gövdenin tekerlekler üzerinde çökmesi (piksel).</summary>
        public double PressDepth { get; private set; }

        /// <summary>Fareyle tutuldu ama henüz kaldırılmadı (basılı tutma).</summary>
        public bool IsPressed { get; set; }

        /// <summary>Fare eşiği aştı ve araç gerçekten havaya kaldırıldı.</summary>
        public bool DragLifted { get; set; }

        /// <summary>İmlece doğru meraklı eğilme (derece).</summary>
        public double CuriousLean { get; private set; }
        private double curiousTarget;
        private double curiousHold;
        private double curiousDwell;

        /// <summary>Baş dönmesi süresi (kare). Elde hızlıca sağa sola sallanınca başlar.</summary>
        public double DizzyTimer { get; private set; }
        public double DizzyWobble { get; private set; }
        /// <summary>Baş dönmesi yeni başladı; çizim tarafı ses/efekt için okuyup sıfırlar.</summary>
        public bool PendingDizzy { get; set; }
        /// <summary>Far yakıp söndürme parlaklığı (0-10): okşanınca iki kez, burna dokununca bir kez.</summary>
        public double HeadlightFlash { get; private set; }

        /// <summary>Farları bir anlığına yakar (müzik vuruşu); güç 0..1, sonra kendiliğinden söner.</summary>
        public void PulseHeadlights(double strength)
            => HeadlightFlash = Math.Max(HeadlightFlash, 10 * Math.Clamp(strength, 0, 1));
        private double blinkTimer;
        private bool doubleBlink;

        /// <summary>Rölantide ara sıra gaz verdi; çizim tarafı egzozdan duman çıkarıp sıfırlar.</summary>
        public bool PendingRevPuff { get; set; }
        private double idleRevTimer = 600 + Random.Shared.Next(900);

        private int shakeFlips;
        private int shakeDirection;
        private double shakeWindow;

        /// <summary>Gövdeye göre tekerleklerin dikey kaydırması: süspansiyon ve basma çökmesinde
        /// tekerlekler yerde kalır, havadayken sarkar. Duvar/tavanda uygulanmaz.</summary>
        public double WheelShiftY(double limit)
        {
            if (EdgeSide != 0) return 0;
            double shift = -(SuspensionOffset + PressDepth + RoadRumbleOffset) + WheelDrop;
            return Math.Clamp(shift, -limit, limit);
        }

        /// <summary>İmleç yakındayken çağrılır (dx: imleç - araç, piksel).</summary>
        public void NoticeCursor(double dx)
        {
            if (IsDragged || IsDriven || EdgeSide != 0) return;
            double speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
            if (speed > 0.6) return;
            curiousTarget = Math.Clamp(dx / 90.0, -1, 1) * 3.0;
            curiousHold = 12;
        }

        /// <summary>Tıklanan bölgeye göre tepki verir. sideFrac: araç merkezine göre -1 (sol) ile
        /// +1 (sağ) arası yatay konum.</summary>
        public PokeZone Poke(double sideFrac)
        {
            if (IsBrokenDown) Repair();
            Happiness = Math.Min(100, Happiness + 6);

            double noseScreenDir = FacingLeft ? -1.0 : 1.0;
            double towardNose = sideFrac * noseScreenDir;
            bool canNudge = !IsDriven && EdgeSide == 0 && !IsFlying;

            if (towardNose > 0.3)
            {
                // Burna dokunuldu: irkilip geri çekilir, burun havaya kalkar.
                pitchVelocity -= NoseDownSign * 2.6;
                StartBlink(false);
                if (canNudge) VelocityX = -noseScreenDir * 1.4;
                return PokeZone.Front;
            }
            if (towardNose < -0.3)
            {
                // Arkadan dürtüldü: öne doğru sıçrar, burun dalar.
                pitchVelocity += NoseDownSign * 2.2;
                if (canNudge) VelocityX = noseScreenDir * 1.8;
                return PokeZone.Rear;
            }

            // Tavana dokunuldu: süspansiyon çöküp geri yaylanır, küçük bir sekme.
            suspensionVelocity += 3.5;
            if (canNudge) VelocityY -= 2.2;
            return PokeZone.Roof;
        }

        /// <summary>Okşandı: farlarını iki kez yakıp söndürür, sevinçle hafifçe zıplar.</summary>
        public void Pet()
        {
            if (IsBrokenDown) Repair();
            Happiness = Math.Min(100, Happiness + 15);
            StartBlink(true);
            suspensionVelocity -= 2.2;
            pitchVelocity -= NoseDownSign * 0.8;
        }

        private void StartBlink(bool twice)
        {
            doubleBlink = twice;
            blinkTimer = twice ? 46 : 20;
        }

        /// <summary>Basılı tutma bırakılınca birikmiş çökmeyi yaya aktarır (yukarı sekme).</summary>
        public void ReleasePress()
        {
            if (PressDepth > 0.5)
            {
                suspensionOffsetBacking += PressDepth;
                suspensionVelocity -= PressDepth * 0.25;
            }
            PressDepth = 0;
            IsPressed = false;
        }

        /// <summary>Ek görsel katmanı bir kare ilerletir (UpdateVisualAnimationState içinden).</summary>
        private void UpdateMotionLayer(double dt, bool airborne, double speed)
        {
            // Yunuslama: DriveTilt hedef, hafif az sönümlü yay ile izlenir.
            double pitchTarget = DriveTilt;
            double pv = BodyPitch;
            Easing.Spring(ref pv, ref pitchVelocity, pitchTarget, stiffness: 0.09, damping: 0.11, dt);
            BodyPitch = Math.Clamp(pv, -12, 12);

            // Yol titreşimi: zeminde hareket ederken hızla artan ince sarsıntı ve ara sıra tümsek.
            bool rolling = !IsDragged && !airborne && EdgeSide == 0 && speed > 0.5 && Type != "helicopter" && !IsFlying;
            if (rolling)
            {
                double k = Math.Min(speed / 4.0, 1.0);
                // Eski hız (0.9 + hız*0.35 rad/kare, 2.3 kat harmonik) kare hızının yarısını aşıyor,
                // titreşim kırık bir sarsıntıya dönüşüp giden araç çok titriyordu. Artık yavaş ve
                // en fazla ~1 piksel.
                rumblePhase += Math.Min(0.25 + speed * 0.04, 0.55) * dt;
                if (rumblePhase > 1e6) rumblePhase = 0;
                double wave = Math.Sin(rumblePhase) * 0.6 + Math.Sin(rumblePhase * 1.7 + 1.1) * 0.4;
                RoadRumbleOffset = wave * Math.Min(Height * 0.006 * k, 1.0);
                if (Random.Shared.NextDouble() < 0.002 * k * dt)
                    suspensionVelocity += 0.4 + Random.Shared.NextDouble() * 0.6;
            }
            else
            {
                RoadRumbleOffset = 0;
            }

            // Elde sallanma: yatay taşıma hızına göre geride kalan sarkaç; durunca salınarak dengelenir.
            if (IsDragged && DragLifted)
            {
                double dragVx = double.IsNaN(lastDragX) || dt <= 0 ? 0 : (X - lastDragX) / dt;
                lastDragX = X;
                double massK = Math.Clamp(1.2 / Math.Sqrt(Math.Max(0.1, Mass)), 0.4, 1.4);
                double swingTarget = Math.Clamp(-dragVx * 1.6 * massK, -32, 32);
                double sw = DragSwing;
                Easing.Spring(ref sw, ref swingVelocity, swingTarget, stiffness: 0.07, damping: 0.06, dt);
                DragSwing = Math.Clamp(sw, -40, 40);
                TrackShake(dragVx, dt);
            }
            else
            {
                lastDragX = double.NaN;
                double sw = DragSwing;
                Easing.Spring(ref sw, ref swingVelocity, 0, stiffness: 0.12, damping: 0.16, dt);
                DragSwing = Math.Abs(sw) < 0.02 && Math.Abs(swingVelocity) < 0.02 ? 0 : sw;
                if (DragSwing == 0) swingVelocity = 0;
                shakeFlips = 0;
                shakeWindow = 0;
            }

            // Tekerlek sarkması: havaya kaldırılınca süspansiyon uzar.
            double dropTarget = IsDragged && DragLifted ? Height * 0.16 : 0;
            double wd = WheelDrop;
            Easing.Spring(ref wd, ref wheelDropVelocity, dropTarget, stiffness: 0.18, damping: 0.2, dt);
            WheelDrop = Math.Max(0, wd);

            // Basılı tutma: gövde yavaşça tekerlekler üzerine çöker.
            if (IsPressed && IsDragged && !DragLifted)
                PressDepth = Easing.Approach(PressDepth, Height * 0.24, 0.06, dt);
            else if (!IsPressed)
                PressDepth = Easing.Approach(PressDepth, 0, 0.3, dt);

            // Merak: imleç yakındaysa ona doğru eğilir; uzun bekleyince ona doğru döner.
            if (curiousHold > 0)
            {
                curiousHold -= dt;
                curiousDwell += dt;
                if (curiousDwell > 70 && !IsDriven && speed < 0.2 && Math.Abs(curiousTarget) > 0.8 && CustomPath.Count == 0)
                    FacingLeft = curiousTarget < 0;
            }
            else
            {
                curiousTarget = 0;
                curiousDwell = 0;
            }
            if (IsDragged || IsDriven || EdgeSide != 0) curiousTarget = 0;
            CuriousLean = Easing.Approach(CuriousLean, curiousTarget, 0.1, dt);

            // Far kırpma deseni
            if (blinkTimer > 0)
            {
                blinkTimer = Math.Max(0, blinkTimer - dt);
                bool on = doubleBlink ? (blinkTimer > 32 || (blinkTimer > 10 && blinkTimer < 22)) : blinkTimer > 6;
                HeadlightFlash = on ? 10 : Math.Max(0, HeadlightFlash - 2.5 * dt);
            }
            else
            {
                HeadlightFlash = Math.Max(0, HeadlightFlash - 2.5 * dt);
            }
            UpdateLights(dt);

            // Rölantide canlılık: ara sıra kısa bir gaz (gövde sallanır, egzozdan duman), bazen far kırpar.
            bool idleHere = HasEngine && Fuel > 0 && !IsDragged && !IsDriven && !airborne && EdgeSide == 0 && speed < 0.3;
            if (idleHere)
            {
                idleRevTimer -= dt;
                if (idleRevTimer <= 0)
                {
                    idleRevTimer = 900 + Random.Shared.Next(1500);
                    if (Random.Shared.NextDouble() < 0.35)
                    {
                        StartBlink(false);
                    }
                    else
                    {
                        pitchVelocity -= NoseDownSign * 1.3;
                        suspensionVelocity += 0.6;
                        PendingRevPuff = true;
                    }
                }
            }

            // Baş dönmesi sallantısı
            if (DizzyTimer > 0)
            {
                DizzyTimer = Math.Max(0, DizzyTimer - dt);
                double fade = Math.Min(1.0, DizzyTimer / 40.0);
                DizzyWobble = Math.Sin(DizzyTimer * 0.22) * 7.0 * fade;
            }
            else
            {
                DizzyWobble = 0;
            }
        }

        /// <summary>Elde hızlı yön değiştirmeleri sayar; kısa sürede çok sallanırsa başı döner.</summary>
        private void TrackShake(double dragVx, double dt)
        {
            shakeWindow += dt;
            if (Math.Abs(dragVx) > 5)
            {
                int dir = Math.Sign(dragVx);
                if (shakeDirection != 0 && dir != shakeDirection) shakeFlips++;
                shakeDirection = dir;
            }
            if (shakeWindow > 60)
            {
                shakeWindow = 0;
                shakeFlips = 0;
            }
            if (shakeFlips >= 5 && DizzyTimer <= 0)
            {
                DizzyTimer = 200;
                PendingDizzy = true;
                Happiness = Math.Max(0, Happiness - 8);
                shakeFlips = 0;
                shakeWindow = 0;
            }
        }
    }
}
