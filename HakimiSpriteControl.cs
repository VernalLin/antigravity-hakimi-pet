using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace HakimiPet
{
    public enum ActionOverlay
    {
        None,
        Petting,
        ShyPoke,
        Startled,
        EatingSnack,
        FullRefuse,
        SpinJump,
        StretchWake,
        Dizzy,
        Walking,
        CuriousLook,
        HoldNote,
        GamingChill,
        OverloadWarn,
        DanceShow
    }

    public enum PeekEdge
    {
        None,
        Top,
        Right,
        Left
    }

    public enum ParticleKind
    {
        Heart,
        Sparkle,
        FishCookie,
        AngerVein,
        DizzyStar,
        MusicNote,
        SleepZ,
        CodeGlyph,
        TerminalGlyph,
        Exclaim,
        FootDust
    }

    public class HakimiSpriteControl : Canvas
    {
        private readonly Dictionary<string, BitmapSource> _sprites = new Dictionary<string, BitmapSource>();
        private readonly Canvas _spriteRig;
        private readonly System.Windows.Controls.Image _prevImage;
        private readonly System.Windows.Controls.Image _mainImage;
        private readonly TranslateTransform _moveTransform;
        private readonly RotateTransform _rotateTransform;
        private readonly SkewTransform _skewTransform;
        private readonly ScaleTransform _scaleTransform;
        private readonly Ellipse _groundShadow;
        private readonly ScaleTransform _shadowScale;
        private readonly Canvas _accessoryLayer;
        private readonly System.Windows.Shapes.Path _lv2Star;
        private readonly Canvas _lv3Charm;
        private readonly Ellipse _lv4Halo;
        private readonly Canvas _fxLayer;
        private readonly List<ParticleItem> _particles = new List<ParticleItem>();
        private readonly Random _rng = new Random();

        private int _affectionLevel = 1;
        private bool _showAccessory = true;
        private bool _isPerching = false;
        private string _activeSkin = "";
        private int _walkRightCount = 2;
        private int _walkLeftCount = 2;
        private int _actionVariant = 0;
        private int _moodVariant = 0;
        private bool _musicDanceActive = false;
        private float _musicPeak = 0f;
        private double _musicNoteCooldown = 0.0;
        private int _danceFrameCount = 0;
        private double _dancePhase = 0.0;
        private int _idleAnimCount = 0;
        private int _codingAnimCount = 0;
        private int _sleepyAnimCount = 0;
        private int _happyAnimCount = 0;
        private double _loopAnimPhase = 0.0;

        private PetMood _mood = PetMood.Idle;
        private ActionOverlay _action = ActionOverlay.None;
        private double _actionTimer;
        private double _actionDuration;
        private string _currentKey = "";
        private double _crossfade = 1.0; // 0..1 transition progress
        private double _crossfadeDuration = 0.14;

        // 3-phase (Intro -> Loop -> Outro) video sequence controller for seamless transitions
        private string _activeSeqPrefix = "";
        private int _activeSeqCount = 0;
        private double _seqFrame = 0.0;
        private int _seqDir = 1;
        private bool _seqInLoop = false;
        private bool _seqOutro = false;
        public bool IsSeqOutroActive { get { return _seqOutro; } }

        // Blink state (only on "idle" sprite)
        private double _time;
        private double _nextBlinkTime = 3.2;
        private double _blinkRemain;

        // Motion & physics visuals
        private bool _isDragging;
        private bool _isAirborne;
        private double _dragSway;
        private double _dragTargetSway;
        private double _leanTarget; // subtle lean in movement/cursor direction (NO mirror flip!)
        private double _leanCurrent;
        private double _squashPulse;
        private double _hopVelocityY;
        private double _hopOffsetY;
        private double _spinAngle;
        private double _walkPhase;
        private double _walkDir = 1.0; // +1 right, -1 left
        private int _lastWalkStepIndex = -1;
        private double _skewCurrent;
        // Peeking from behind AGY window border (sneaky multi-stage choreography!)
        private PeekEdge _peekEdge = PeekEdge.None;
        private double _peekProgress = 0.0;     // 0 = hidden behind border, 1 = full sneaky peek
        private double _peekTarget = 0.0;
        private double _peekElapsed = 0.0;      // tracks ear-first -> eyes-out -> look-around stages
        private double _peekShyDip = 0.0;       // briefly dips back when clicked/spotted
        private double _peekCursorHide = 0.0;   // smoothly ducks down when cursor approaches!
        private bool _cursorNearPeek = false;
        private double _peekLookAngle = 0.0;
        private double _peekLookTarget = 0.0;
        private double _nextPeekGlanceTime = 2.0;
        private readonly TranslateTransform _peekShiftTransform;

        private double _fxTimer;
        private double _nextIdleQuirkTime = 11.0;

        /// <summary>
        /// 当前步态推进系数 (0.25..1.75)，用于让主窗口按真实迈步节奏前冲/落地，告别匀速滑冰感。
        /// </summary>
        public double WalkStrideSpeedFactor
        {
            get
            {
                if (_action != ActionOverlay.Walking) return 1.0;
                double s = Math.Abs(Math.Sin(_walkPhase * Math.PI));
                return 0.78 + 0.34 * s;
            }
        }

        private class ParticleItem
        {
            public UIElement Visual;
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public double Gravity;
            public double Life;
            public double MaxLife;
        }

        public bool IsPerformingAction
        {
            get { return _action != ActionOverlay.None && _action != ActionOverlay.Walking; }
        }

        public ActionOverlay CurrentAction
        {
            get { return _action; }
        }

        public string CurrentPoseCategory
        {
            get
            {
                if (_currentKey == "sleepy") return "lying";
                if (_currentKey == "coding" || _currentKey == "eating" || _currentKey == "full") return "sitting";
                return "standing";
            }
        }

        public HakimiSpriteControl()
        {
            Width = 240;
            Height = 240;
            Background = Brushes.Transparent;
            ClipToBounds = false;

            LoadSprites();

            _groundShadow = new Ellipse
            {
                Width = 112,
                Height = 18,
                Fill = new SolidColorBrush(Color.FromArgb(62, 42, 32, 82))
            };
            _shadowScale = new ScaleTransform(1.0, 1.0, 56, 9);
            _groundShadow.RenderTransform = _shadowScale;
            SetLeft(_groundShadow, 64);
            SetTop(_groundShadow, 214);
            Children.Add(_groundShadow);

            // Dual-image rig for silky 0.11s crossfades without per-frame shader Effect cost
            _spriteRig = new Canvas { Width = 230, Height = 230, IsHitTestVisible = true, Background = Brushes.Transparent };
            _prevImage = new System.Windows.Controls.Image { Width = 230, Height = 230, Stretch = Stretch.Uniform, Opacity = 0.0 };
            _mainImage = new System.Windows.Controls.Image { Width = 230, Height = 230, Stretch = Stretch.Uniform, Opacity = 1.0 };
            RenderOptions.SetBitmapScalingMode(_prevImage, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(_mainImage, BitmapScalingMode.HighQuality);
            _spriteRig.Children.Add(_prevImage);
            _spriteRig.Children.Add(_mainImage);

            // Unlockable affection-level visual accessories (move & scale smoothly with _spriteRig!)
            _accessoryLayer = new Canvas { Width = 230, Height = 230, IsHitTestVisible = false };
            _lv4Halo = new Ellipse
            {
                Width = 92,
                Height = 20,
                Stroke = new LinearGradientBrush(Color.FromArgb(220, 255, 224, 130), Color.FromArgb(220, 194, 152, 255), 0),
                StrokeThickness = 3.2,
                Fill = new SolidColorBrush(Color.FromArgb(36, 255, 232, 165)),
                Visibility = Visibility.Collapsed
            };
            SetLeft(_lv4Halo, 69);
            SetTop(_lv4Halo, 4);
            _accessoryLayer.Children.Add(_lv4Halo);

            _lv2Star = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 9,0 Q 10.5,7.5 18,9 Q 10.5,10.5 9,18 Q 7.5,10.5 0,9 Q 7.5,7.5 9,0 Z"),
                Fill = new LinearGradientBrush(Color.FromRgb(255, 236, 145), Color.FromRgb(198, 162, 255), 45),
                Stroke = new SolidColorBrush(Color.FromRgb(138, 108, 198)),
                StrokeThickness = 1.0,
                Visibility = Visibility.Collapsed
            };
            SetLeft(_lv2Star, 178);
            SetTop(_lv2Star, 26);
            _accessoryLayer.Children.Add(_lv2Star);

            _lv3Charm = new Canvas { Width = 28, Height = 18, Visibility = Visibility.Collapsed };
            System.Windows.Shapes.Path fishCharm = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 2,9 Q 10,1 19,7 L 26,2 L 24,9 L 26,16 L 19,11 Q 10,17 2,9 Z"),
                Fill = new LinearGradientBrush(Color.FromRgb(255, 226, 130), Color.FromRgb(255, 168, 92), 90),
                Stroke = new SolidColorBrush(Color.FromRgb(148, 86, 46)),
                StrokeThickness = 1.2
            };
            Ellipse fishEye = new Ellipse { Width = 2.8, Height = 2.8, Fill = new SolidColorBrush(Color.FromRgb(82, 48, 32)) };
            SetLeft(fishEye, 7); SetTop(fishEye, 7.2);
            _lv3Charm.Children.Add(fishCharm);
            _lv3Charm.Children.Add(fishEye);
            SetLeft(_lv3Charm, 22);
            SetTop(_lv3Charm, 34);
            _accessoryLayer.Children.Add(_lv3Charm);

            _spriteRig.Children.Add(_accessoryLayer);

            _scaleTransform = new ScaleTransform(1.0, 1.0, 115, 215);
            _skewTransform = new SkewTransform(0.0, 0.0, 115, 215);
            _rotateTransform = new RotateTransform(0.0, 115, 132);
            _moveTransform = new TranslateTransform(0.0, 0.0);
            _peekShiftTransform = new TranslateTransform(0.0, 0.0);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(_scaleTransform);
            tg.Children.Add(_skewTransform);
            tg.Children.Add(_rotateTransform);
            tg.Children.Add(_moveTransform);
            tg.Children.Add(_peekShiftTransform);
            _spriteRig.RenderTransform = tg;

            SetLeft(_spriteRig, 5);
            SetTop(_spriteRig, 4);
            Children.Add(_spriteRig);

            _fxLayer = new Canvas { IsHitTestVisible = false };
            Children.Add(_fxLayer);

            SwitchSprite("idle", true);
        }

        public void ReloadSkin(string skinName)
        {
            _activeSkin = skinName ?? "";
            _sprites.Clear();
            ResetVideoSeq();
            LoadSprites();
            _currentKey = "";
            SwitchSprite("idle", true);
        }

        public static string[] ListAvailableSkins()
        {
            List<string> list = new List<string>();
            try
            {
                string skinsDir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "skins");
                if (Directory.Exists(skinsDir))
                {
                    string[] dirs = Directory.GetDirectories(skinsDir);
                    for (int i = 0; i < dirs.Length; i++)
                    {
                        string name = System.IO.Path.GetFileName(dirs[i]);
                        if (!string.IsNullOrEmpty(name)) list.Add(name);
                    }
                }
            }
            catch { }
            return list.ToArray();
        }

        private void LoadSprites()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string[] keys = new string[]
            {
                "idle", "idle_blink", "thinking", "coding", "coding_2", "searching",
                "hissing", "happy", "happy_2", "sleepy", "sleepy_2", "dragged",
                "shy", "eating", "eating_2", "startled", "dizzy",
                "stretch", "full",
                "walk_r1", "walk_r2", "walk_r3", "walk_r4",
                "walk_l1", "walk_l2", "walk_l3", "walk_l4",
                "peek_top", "peek_left", "peek_right", "perch",
                "music", "overload", "gaming", "note"
            };
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string skinDir = string.IsNullOrEmpty(_activeSkin) ? "" : System.IO.Path.Combine(baseDir, "skins", _activeSkin);

            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                BitmapImage bmp = TryLoadSkinOrEmbedded(asm, baseDir, skinDir, k + ".png");
                if (bmp != null) _sprites[k] = bmp;
            }

            // Slice 5 high-FPS global-aligned video sprite sheets into frozen CroppedBitmaps
            LoadSpriteSheet(asm, baseDir, skinDir, "sheet_idle_anim.png", "idle_anim_", 4, 28);
            LoadSpriteSheet(asm, baseDir, skinDir, "sheet_coding_anim.png", "coding_anim_", 4, 28);
            LoadSpriteSheet(asm, baseDir, skinDir, "sheet_sleepy_anim.png", "sleepy_anim_", 4, 28);
            LoadSpriteSheet(asm, baseDir, skinDir, "sheet_happy_anim.png", "happy_anim_", 4, 28);
            LoadSpriteSheet(asm, baseDir, skinDir, "sheet_dance_anim.png", "dance_", 4, 28);

            _walkRightCount = CountSeq("walk_r", 4, false);
            if (_walkRightCount < 1) _walkRightCount = 1;
            _walkLeftCount = CountSeq("walk_l", 4, false);
            if (_walkLeftCount < 1) _walkLeftCount = 1;
            _danceFrameCount = CountSeq("dance_", 32, true);
            _idleAnimCount = CountSeq("idle_anim_", 32, true);
            _codingAnimCount = CountSeq("coding_anim_", 32, true);
            _sleepyAnimCount = CountSeq("sleepy_anim_", 32, true);
            _happyAnimCount = CountSeq("happy_anim_", 32, true);
        }

        private static BitmapImage TryLoadSkinOrEmbedded(Assembly asm, string baseDir, string skinDir, string fileName)
        {
            if (!string.IsNullOrEmpty(skinDir))
            {
                string skinFile = System.IO.Path.Combine(skinDir, fileName);
                if (File.Exists(skinFile))
                {
                    BitmapImage skinBmp = TryLoadDisk(skinFile);
                    if (skinBmp != null) return skinBmp;
                }
            }
            BitmapImage bmp = TryLoadResource(asm, fileName);
            if (bmp == null)
            {
                string disk = System.IO.Path.Combine(baseDir, "assets", fileName);
                if (File.Exists(disk)) bmp = TryLoadDisk(disk);
            }
            return bmp;
        }

        private void LoadSpriteSheet(Assembly asm, string baseDir, string skinDir, string sheetFile, string prefix, int cols, int frameCount)
        {
            BitmapImage sheet = TryLoadSkinOrEmbedded(asm, baseDir, skinDir, sheetFile);
            if (sheet == null) return;

            int rows = (int)Math.Ceiling((double)frameCount / cols);
            int cellW = sheet.PixelWidth / cols;
            int cellH = sheet.PixelHeight / rows;
            if (cellW <= 0 || cellH <= 0) return;

            for (int i = 0; i < frameCount; i++)
            {
                int col = i % cols;
                int row = i / cols;
                try
                {
                    CroppedBitmap cb = new CroppedBitmap(sheet, new Int32Rect(col * cellW, row * cellH, cellW, cellH));
                    cb.Freeze();
                    _sprites[string.Format("{0}{1:D2}", prefix, i + 1)] = cb;
                }
                catch { }
            }
        }

        private int CountSeq(string prefix, int maxCount, bool twoDigit)
        {
            int count = 0;
            for (int i = 1; i <= maxCount; i++)
            {
                string key = twoDigit ? string.Format("{0}{1:D2}", prefix, i) : (prefix + i);
                if (_sprites.ContainsKey(key)) count = i;
                else break;
            }
            return count;
        }

        private static BitmapImage TryLoadResource(Assembly asm, string resName)
        {
            try
            {
                using (Stream s = asm.GetManifestResourceStream(resName))
                {
                    if (s == null) return null;
                    MemoryStream ms = new MemoryStream();
                    s.CopyTo(ms);
                    ms.Position = 0;
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }

        private static BitmapImage TryLoadDisk(string path)
        {
            try
            {
                MemoryStream ms = new MemoryStream(File.ReadAllBytes(path));
                BitmapImage bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private void SwitchSprite(string key, bool instant)
        {
            if (_currentKey == key) return;
            BitmapSource next;
            if (!_sprites.TryGetValue(key, out next))
            {
                if (!_sprites.TryGetValue("idle", out next)) return;
            }

            bool blinkSwap = (_currentKey == "idle" && key == "idle_blink") || (_currentKey == "idle_blink" && key == "idle");
            bool walkSwap = (_action == ActionOverlay.Walking) && key.StartsWith("walk_", StringComparison.Ordinal);
            bool seqSwap = SameSeqPrefix(_currentKey, key, "dance_") ||
                           SameSeqPrefix(_currentKey, key, "idle_anim_") ||
                           SameSeqPrefix(_currentKey, key, "coding_anim_") ||
                           SameSeqPrefix(_currentKey, key, "sleepy_anim_") ||
                           SameSeqPrefix(_currentKey, key, "happy_anim_");

            if (instant || blinkSwap || walkSwap || seqSwap || _mainImage.Source == null)
            {
                _mainImage.Source = next;
                _mainImage.Opacity = 1.0;
                _prevImage.Opacity = 0.0;
                _crossfade = 1.0;
            }
            else
            {
                _prevImage.Source = _mainImage.Source;
                _prevImage.Opacity = 1.0;
                _mainImage.Source = next;
                _mainImage.Opacity = 0.0;
                _crossfade = 0.0;
                if (!walkSwap) _squashPulse = Math.Max(_squashPulse, 0.72);
            }
            _currentKey = key;
        }

        public bool IsPerching
        {
            get { return _isPerching; }
        }

        public void SetPerching(bool perching)
        {
            if (_isPerching != perching)
            {
                _isPerching = perching;
                if (perching)
                {
                    _action = ActionOverlay.None;
                    _squashPulse = 0.85;
                }
            }
        }

        public void SetAffectionVisual(int level, bool showAccessory)
        {
            _affectionLevel = level;
            _showAccessory = showAccessory;
        }

        public void SetMusicBeat(bool active, float peak)
        {
            _musicDanceActive = active;
            _musicPeak = peak;
        }

        public void TriggerHoldNote()
        {
            StartAction(ActionOverlay.HoldNote, 3.2);
            TriggerHop(115);
            _squashPulse = 1.15;
            EmitBurst(ParticleKind.Sparkle, 3);
        }

        public void TriggerGamingCheer()
        {
            StartAction(ActionOverlay.GamingChill, 4.2);
            TriggerHop(125);
            _squashPulse = 1.15;
            EmitBurst(ParticleKind.Sparkle, 3);
        }

        public void TriggerOverloadAlert()
        {
            StartAction(ActionOverlay.OverloadWarn, 4.2);
            _squashPulse = 1.2;
            EmitParticle(ParticleKind.Exclaim, 154, 30, 8, -28, 0, 1.1);
        }

        public void TriggerDanceShow(double seconds)
        {
            StartAction(ActionOverlay.DanceShow, seconds);
            _dancePhase = 0.0;
            EmitBurst(ParticleKind.MusicNote, 3);
            EmitBurst(ParticleKind.Sparkle, 3);
        }

        public void TriggerWaitingTap()
        {
            TriggerHop(175);
            _squashPulse = 1.25;
            EmitParticle(ParticleKind.Exclaim, 116, 24, 0, -34, 0, 1.1);
            EmitBurst(ParticleKind.Sparkle, 2);
        }

        public bool IsPeeking
        {
            get { return _peekEdge != PeekEdge.None && (_peekTarget > 0.01 || _peekProgress > 0.02); }
        }

        public PeekEdge ActivePeekEdge
        {
            get { return _peekEdge; }
        }

        public void SetPeekMode(PeekEdge edge, bool peekOut)
        {
            if (edge == PeekEdge.None || !peekOut)
            {
                _peekTarget = 0.0;
                if (edge == PeekEdge.None)
                {
                    _peekEdge = PeekEdge.None;
                    _peekProgress = 0.0;
                    _peekShiftTransform.X = 0;
                    _peekShiftTransform.Y = 0;
                    Clip = null;
                }
                return;
            }

            if (_peekEdge != edge)
            {
                _peekEdge = edge;
                _peekProgress = 0.0;
                _peekElapsed = 0.0;
                _peekLookAngle = 0.0;
                _peekLookTarget = 0.0;
                _nextPeekGlanceTime = 1.6;
            }
            _peekTarget = 1.0;
            _action = ActionOverlay.None;
        }

        public void SetPeekCursorNear(bool isNear)
        {
            _cursorNearPeek = isNear;
        }

        public void TriggerPeekSpotted()
        {
            // Cute startled/shy dip back behind the border when clicked!
            _peekShyDip = 1.0;
            EmitParticle(ParticleKind.Heart, 118, 46, (_rng.NextDouble() - 0.5) * 24, -26, 0, 1.0);
        }

        public void SetMood(PetMood mood)
        {
            if (_mood != mood)
            {
                _mood = mood;
                _moodVariant = _rng.Next(2);
                if (mood == PetMood.Happy)
                {
                    TriggerHop(160);
                    EmitBurst(ParticleKind.Heart, 3);
                    EmitBurst(ParticleKind.Sparkle, 2);
                }
                else if (mood == PetMood.Hissing)
                {
                    TriggerHop(135);
                    EmitBurst(ParticleKind.AngerVein, 2);
                }
                else if (mood == PetMood.Worried)
                {
                    EmitParticle(ParticleKind.Exclaim, 152, 34, 8, -26, 0, 1.05);
                }
            }
        }

        public void SetLeanDirection(double dir)
        {
            // dir in [-1..1]; subtle head/body tilt toward interest without mirroring heterochromia!
            _leanTarget = Math.Max(-1.0, Math.Min(1.0, dir)) * 3.2;
        }

        public void SetWalking(bool walking, double directionSign)
        {
            if (walking)
            {
                _walkDir = (directionSign < 0) ? -1.0 : 1.0;
                _leanTarget = 0.0;
                if (_action == ActionOverlay.None || _action == ActionOverlay.Walking)
                {
                    if (_action != ActionOverlay.Walking)
                    {
                        _walkPhase = 0;
                        _lastWalkStepIndex = -1;
                    }
                    _action = ActionOverlay.Walking;
                    _actionTimer = 0;
                    _actionDuration = 999.0;
                }
            }
            else if (_action == ActionOverlay.Walking)
            {
                _action = ActionOverlay.None;
                _leanTarget = 0;
                // Gentle braking squash when stopping!
                _squashPulse = Math.Max(_squashPulse, 0.9);
            }
        }

        public void SetAirborne(bool airborne, double vx)
        {
            if (_isAirborne && !airborne)
            {
                _squashPulse = 1.35; // landing cushion squash!
            }
            _isAirborne = airborne;
            if (airborne)
            {
                _dragTargetSway = Math.Max(-22, Math.Min(22, -vx * 0.035));
            }
        }

        public void SetDragging(bool dragging, double vx)
        {
            if (_isDragging && !dragging)
            {
                _squashPulse = 1.18;
            }
            _isDragging = dragging;
            if (dragging)
            {
                _action = ActionOverlay.None;
                _dragTargetSway = Math.Max(-26, Math.Min(26, -vx * 1.45));
            }
            else if (!_isAirborne)
            {
                _dragTargetSway = 0;
            }
        }

        public void TriggerHeadPat(bool gentleRub)
        {
            StartAction(ActionOverlay.Petting, gentleRub ? 1.5 : 2.3);
            _squashPulse = gentleRub ? 0.85 : 1.3;
            if (!gentleRub) TriggerHop(110);
            EmitParticle(ParticleKind.Heart, 96 + _rng.Next(-26, 27), 32, (_rng.NextDouble() - 0.5) * 28, -34, 0, 1.15);
            if (!gentleRub)
            {
                EmitParticle(ParticleKind.MusicNote, 136 + _rng.Next(-20, 21), 38, (_rng.NextDouble() - 0.5) * 24, -30, 0, 1.15);
            }
        }

        public void TriggerShyPoke()
        {
            StartAction(ActionOverlay.ShyPoke, 2.1);
            _squashPulse = 1.25;
            EmitParticle(ParticleKind.Heart, 82 + _rng.Next(0, 72), 46, (_rng.NextDouble() - 0.5) * 26, -26, 0, 1.0);
        }

        public void TriggerTailStartle()
        {
            StartAction(ActionOverlay.Startled, 2.0);
            TriggerHop(235);
            _squashPulse = 1.3;
            EmitParticle(ParticleKind.Exclaim, 115, 24, 0, -42, 0, 0.95);
            EmitParticle(ParticleKind.Sparkle, 152, 42, 22, -34, 0, 1.0);
        }

        public void TriggerEatSnack()
        {
            StartAction(ActionOverlay.EatingSnack, 2.8);
            TriggerHop(125);
            _squashPulse = 1.25;
            EmitParticle(ParticleKind.FishCookie, 114, 14, (_rng.NextDouble() - 0.5) * 14, 36, 185, 0.72);
            EmitBurst(ParticleKind.Heart, 3);
        }

        public void TriggerFullRefuse()
        {
            StartAction(ActionOverlay.FullRefuse, 2.6);
            _squashPulse = 1.1;
            EmitParticle(ParticleKind.MusicNote, 148, 44, 12, -22, 0, 1.1);
        }

        public void TriggerSpinJump()
        {
            StartAction(ActionOverlay.SpinJump, 1.35);
            TriggerHop(285);
            _spinAngle = 0;
            EmitBurst(ParticleKind.Sparkle, 4);
            EmitBurst(ParticleKind.Heart, 3);
        }

        public void TriggerStretchWake()
        {
            StartAction(ActionOverlay.StretchWake, 2.3);
            _squashPulse = 1.15;
            EmitParticle(ParticleKind.Sparkle, 148, 36, 12, -26, 0, 1.15);
        }

        public void TriggerCuriousLook()
        {
            StartAction(ActionOverlay.CuriousLook, 2.6);
            EmitParticle(ParticleKind.Sparkle, 152, 38, 10, -24, 0, 1.1);
        }

        public void TriggerDizzy()
        {
            StartAction(ActionOverlay.Dizzy, 2.8);
            _squashPulse = 1.2;
            EmitBurst(ParticleKind.DizzyStar, 3);
        }

        public void TriggerHissBurst()
        {
            _action = ActionOverlay.None;
            TriggerHop(155);
            _squashPulse = 1.3;
            EmitBurst(ParticleKind.AngerVein, 3);
        }

        private void StartAction(ActionOverlay act, double duration)
        {
            _action = act;
            _actionTimer = 0;
            _actionDuration = duration;
            _actionVariant = _rng.Next(2);
        }

        private void TriggerHop(double speed)
        {
            _hopVelocityY = -Math.Abs(speed);
        }

        public void Tick(double dt)
        {
            _time += dt;
            if (_squashPulse > 0) _squashPulse = Math.Max(0, _squashPulse - dt * 5.2);

            // Crossfade progress (smooth 0.14s-0.22s ease transition between distinct poses)
            if (_crossfade < 1.0)
            {
                double dur = (_crossfadeDuration > 0.04) ? _crossfadeDuration : 0.14;
                _crossfade = Math.Min(1.0, _crossfade + dt / dur);
                _mainImage.Opacity = _crossfade;
                _prevImage.Opacity = 1.0 - _crossfade;
            }

            // Natural blink cycle
            if (_blinkRemain > 0)
            {
                _blinkRemain -= dt;
            }
            else if (_time >= _nextBlinkTime)
            {
                _blinkRemain = 0.13;
                _nextBlinkTime = _time + 2.8 + _rng.NextDouble() * 3.8;
            }

            // Internal hop gravity
            if (_hopOffsetY < 0 || _hopVelocityY < 0)
            {
                _hopVelocityY += 980.0 * dt;
                _hopOffsetY += _hopVelocityY * dt;
                if (_hopOffsetY >= 0)
                {
                    _hopOffsetY = 0;
                    _hopVelocityY = 0;
                    _squashPulse = Math.Max(_squashPulse, 1.08);
                }
            }

            // Action timer
            if (_action != ActionOverlay.None && _action != ActionOverlay.Walking)
            {
                _actionTimer += dt;
                if (_actionTimer >= _actionDuration)
                {
                    _action = ActionOverlay.None;
                    _spinAngle = 0;
                }
            }

            // Spontaneous idle quirks
            if (!_isDragging && !_isAirborne && _mood == PetMood.Idle && _action == ActionOverlay.None && _time >= _nextIdleQuirkTime)
            {
                _nextIdleQuirkTime = _time + 12.0 + _rng.NextDouble() * 11.0;
                int pick = _rng.Next(4);
                if (pick == 0) TriggerStretchWake();
                else if (pick == 1) TriggerCuriousLook();
                else if (pick == 2) { TriggerHop(120); EmitParticle(ParticleKind.MusicNote, 142, 42, 10, -26, 0, 1.1); }
                else TriggerShyPoke();
            }

            _dragSway += (_dragTargetSway - _dragSway) * Math.Min(1.0, dt * 11.0);
            if (!_isDragging && !_isAirborne) _dragTargetSway *= Math.Pow(0.05, dt);
            _leanCurrent += (_leanTarget - _leanCurrent) * Math.Min(1.0, dt * 8.0);

            // Choose sprite key
            string desired = ResolveSpriteKey(dt);
            SwitchSprite(desired, false);

            // Compute smooth procedural transform (disable artificial wobble when playing real high-FPS video animations!)
            bool isVideoAnim = _currentKey.StartsWith("idle_anim_", StringComparison.Ordinal) ||
                               _currentKey.StartsWith("coding_anim_", StringComparison.Ordinal) ||
                               _currentKey.StartsWith("sleepy_anim_", StringComparison.Ordinal) ||
                               _currentKey.StartsWith("happy_anim_", StringComparison.Ordinal) ||
                               _currentKey.StartsWith("dance_", StringComparison.Ordinal);

            double breath = isVideoAnim ? 0.0 : Math.Sin(_time * 2.5);
            double squash = Math.Sin(_squashPulse * Math.PI) * 0.078;
            double sx = 1.0 + squash;
            double sy = 1.0 - squash + breath * 0.016;
            double ty = _hopOffsetY;
            double rot = _dragSway + (isVideoAnim ? (_leanCurrent * 0.25) : _leanCurrent);
            double rigOpacity = 1.0;

            if (_isDragging || _isAirborne)
            {
                sx = 0.96;
                sy = 1.04;
                ty = -6.0;
                rot = _dragSway + Math.Sin(_time * 9.0) * 3.5;
            }
            else if (_action == ActionOverlay.SpinJump)
            {
                double prog = Math.Min(1.0, _actionTimer / 0.72);
                _spinAngle = prog * 360.0;
                rot = _spinAngle;
            }
            else if (_action == ActionOverlay.StretchWake)
            {
                double p = Math.Sin(Math.Min(1.0, _actionTimer / _actionDuration) * Math.PI);
                sx = 0.95 + (1.0 - p) * 0.05;
                sy = 1.0 + p * 0.07;
            }
            else if (_action == ActionOverlay.Dizzy)
            {
                rot += Math.Sin(_time * 12.0) * 7.5;
                ty += Math.Sin(_time * 6.0) * 2.0;
            }
            else if (_action == ActionOverlay.Petting)
            {
                rot += Math.Sin(_time * 8.5) * 5.2;
                sy -= Math.Abs(Math.Sin(_time * 4.25)) * 0.035;
            }
            else if (_action == ActionOverlay.EatingSnack)
            {
                // Happy chewing bob!
                ty += -Math.Abs(Math.Sin(_time * 12.0)) * 4.2;
                rot += Math.Sin(_time * 6.0) * 3.2;
            }
            else if (_action == ActionOverlay.ShyPoke)
            {
                rot += Math.Sin(_time * 13.0) * 4.5;
            }
            else if (_action == ActionOverlay.Startled)
            {
                rot += Math.Sin(_time * 26.0) * 4.0;
            }
            else if (_action == ActionOverlay.OverloadWarn)
            {
                rot += Math.Sin(_time * 28.0) * 4.2;
                ty += -Math.Abs(Math.Sin(_time * 16.0)) * 3.5;
            }
            else if (_action == ActionOverlay.GamingChill)
            {
                ty += -Math.Abs(Math.Sin(_time * 6.0)) * 3.5;
                rot += Math.Sin(_time * 3.2) * 3.2;
            }
            else if (_action == ActionOverlay.HoldNote)
            {
                rot += Math.Sin(_time * 3.5) * 3.5;
            }
            else if (_action == ActionOverlay.DanceShow)
            {
                // Pure high-FPS Veo dance animation (no conflicting artificial sway)
                _musicNoteCooldown -= dt;
                if (_musicNoteCooldown <= 0)
                {
                    _musicNoteCooldown = 0.42;
                    EmitParticle((_rng.Next(2) == 0) ? ParticleKind.MusicNote : ParticleKind.Sparkle,
                        66 + _rng.Next(0, 112), 34, (_rng.NextDouble() - 0.5) * 34, -34, 0, 1.15);
                }
            }
            else if (_action == ActionOverlay.None && _mood == PetMood.Idle && _musicDanceActive && _peekEdge == PeekEdge.None && !_isPerching)
            {
                // Subtle beat pulse on top of pure 18fps Veo dance animation
                double p = Math.Min(1.0, _musicPeak * 1.5);
                ty += -p * 4.0;

                _musicNoteCooldown -= dt;
                if (p > 0.16 && _musicNoteCooldown <= 0)
                {
                    _musicNoteCooldown = 0.45;
                    EmitParticle(ParticleKind.MusicNote, 68 + _rng.Next(0, 108), 34, (_rng.NextDouble() - 0.5) * 32, -30 - p * 18, 0, 1.15);
                }
            }
            else if (_action == ActionOverlay.Walking)
            {
                // Natural gentle stride bob for true side-view walk sprites
                double stepBounce = Math.Abs(Math.Sin(_walkPhase * Math.PI));
                ty += -stepBounce * 4.0;
                sx = 1.0 + (1.0 - stepBounce) * 0.018;
                sy = 1.0 - (1.0 - stepBounce) * 0.015;
                rot += Math.Sin(_walkPhase * Math.PI) * 1.4;

                int stepIdx = (int)_walkPhase;
                if (stepIdx != _lastWalkStepIndex)
                {
                    _lastWalkStepIndex = stepIdx;
                    double dustX = (_walkDir > 0) ? 78 : 154;
                    EmitParticle(ParticleKind.FootDust, dustX, 206, -_walkDir * (24 + _rng.Next(0, 18)), -16 - _rng.Next(0, 12), 25, 0.55);
                }
            }
            else if (_mood == PetMood.Coding || _mood == PetMood.RunningCommand)
            {
                if (!isVideoAnim)
                {
                    ty += -Math.Abs(Math.Sin(_time * 14.0)) * 3.5;
                    rot += Math.Sin(_time * 7.0) * 1.8;
                }
            }
            else if (_mood == PetMood.Searching)
            {
                rot += Math.Sin(_time * 2.8) * 3.6;
            }
            else if (_mood == PetMood.Thinking || _mood == PetMood.Worried)
            {
                rot += Math.Sin(_time * 1.8) * 2.8;
            }
            else if (_mood == PetMood.Hissing)
            {
                rot += Math.Sin(_time * 36.0) * 3.4;
                ty += -Math.Abs(Math.Sin(_time * 18.0)) * 4.0;
            }
            else if (_mood == PetMood.WaitingConfirm)
            {
                // Rhythmic attention-grabbing glass-tap hop!
                ty += -Math.Abs(Math.Sin(_time * 8.5)) * 7.5;
                rot += Math.Sin(_time * 8.5) * 4.2;
            }
            else if (_mood == PetMood.Happy)
            {
                if (!isVideoAnim)
                {
                    ty += -Math.Abs(Math.Sin(_time * 7.2)) * 8.5;
                    rot += Math.Sin(_time * 7.2) * 4.2;
                }
            }
            else if (_mood == PetMood.Sleepy || _mood == PetMood.Offline)
            {
                if (!isVideoAnim)
                {
                    double slow = Math.Sin(_time * 1.3);
                    sx = 1.02 + slow * 0.022;
                    sy = 0.97 - slow * 0.022;
                    ty = 5.0;
                }
                rigOpacity = (_mood == PetMood.Offline) ? 0.78 : 1.0;
            }
            else
            {
                if (!isVideoAnim) rot += Math.Sin(_time * 1.6) * 1.6;
            }

            // Smooth peeking slide-out from behind AGY window border + sneaky multi-stage choreography
            if (_peekShyDip > 0) _peekShyDip = Math.Max(0, _peekShyDip - dt * 1.65);
            double hideTarget = (_peekEdge != PeekEdge.None && _cursorNearPeek && _mood != PetMood.Happy) ? 0.52 : 0.0;
            _peekCursorHide += (hideTarget - _peekCursorHide) * Math.Min(1.0, dt * 9.0);

            if (_peekEdge != PeekEdge.None)
            {
                if (_peekTarget > 0.5)
                {
                    _peekElapsed += dt;
                    // Stage 1 (0..0.55s): ears & ahoge cautiously poke out (0.44)
                    // Stage 2 (0.55..0.95s): brief cautious pause checking if coast is clear
                    // Stage 3 (0.95s+): slowly rises to full sneaky eye-level peek (1.0)
                    double stageTarget = (_peekElapsed < 0.85) ? 0.44 : 1.0;
                    double speed = (_peekElapsed < 0.85) ? 5.2 : 3.4;
                    _peekProgress += (stageTarget - _peekProgress) * Math.Min(1.0, dt * speed);

                    // Curious sneaky head glances left/right periodically
                    if (_peekElapsed >= _nextPeekGlanceTime)
                    {
                        _nextPeekGlanceTime = _peekElapsed + 1.8 + _rng.NextDouble() * 2.4;
                        double[] angles = new double[] { -8.5, -3.0, 0.0, 4.5, 9.0 };
                        _peekLookTarget = angles[_rng.Next(angles.Length)];
                    }
                    _peekLookAngle += (_peekLookTarget - _peekLookAngle) * Math.Min(1.0, dt * 4.5);
                }
                else
                {
                    _peekProgress += (0.0 - _peekProgress) * Math.Min(1.0, dt * 7.5);
                    if (_peekProgress < 0.02)
                    {
                        _peekProgress = 0.0;
                        _peekEdge = PeekEdge.None;
                        _peekShiftTransform.X = 0;
                        _peekShiftTransform.Y = 0;
                        _peekCursorHide = 0;
                        Clip = null;
                    }
                }
            }

            // Side-view sprites already have natural forward posture; no skew needed
            double skewTarget = 0.0;
            _skewCurrent += (skewTarget - _skewCurrent) * Math.Min(1.0, dt * 11.0);

            if (_peekEdge != PeekEdge.None && !_isDragging)
            {
                double dip = Math.Sin(_peekShyDip * Math.PI) * 0.48;
                // Strictly <= 0 so sneaky breathing only dips slightly inward behind the border and NEVER floats past it!
                double sneakyWave = (_peekElapsed > 1.2) ? ((Math.Sin(_time * 1.45) - 1.0) * 0.032) : 0.0;
                double earTwitch = (_peekElapsed > 0.35 && _peekElapsed < 0.85) ? ((Math.Sin(_time * 18.0) - 1.0) * 0.012) : 0.0;
                double eff = Math.Max(0.0, Math.Min(1.0, _peekProgress - dip - _peekCursorHide + sneakyWave + earTwitch));

                _groundShadow.Opacity = 0.0;
                _skewTransform.AngleX = 0;
                // Lock scale & rotation while gripping the border so paws never pull away from the window edge
                sx = 1.0;
                sy = 1.0;
                rot = 0.0;

                if (_peekEdge == PeekEdge.Top)
                {
                    // Dedicated peek_top.png opaque bottom is y=231.8 in _pet; tuck +3px into borderY=231.5 so paws never separate
                    double borderY = 231.5;
                    double hiddenOffset = 166.0;
                    double peekedOffset = 3.0;
                    _peekShiftTransform.X = Math.Sin(_time * 0.9) * 2.0; // parallel to top edge only
                    _peekShiftTransform.Y = hiddenOffset - (hiddenOffset - peekedOffset) * eff;
                    Clip = new RectangleGeometry(new Rect(-20, -40, 280, borderY + 40));
                }
                else if (_peekEdge == PeekEdge.Right)
                {
                    // Dedicated peek_right.png opaque left is x=7.9 in _pet; tuck -3px into borderX=8.0 so paws stay glued
                    double borderX = 8.0;
                    double hiddenOffset = -162.0;
                    double peekedOffset = -3.0;
                    _peekShiftTransform.X = hiddenOffset + (peekedOffset - hiddenOffset) * eff;
                    _peekShiftTransform.Y = Math.Sin(_time * 1.2) * 2.0; // parallel to right edge only
                    Clip = new RectangleGeometry(new Rect(borderX, -40, 260, 320));
                }
                else if (_peekEdge == PeekEdge.Left)
                {
                    // Dedicated peek_left.png opaque right is x=231.4 in _pet; tuck +3px into borderX=231.5 so paws stay glued
                    double borderX = 231.5;
                    double hiddenOffset = 162.0;
                    double peekedOffset = 3.0;
                    _peekShiftTransform.X = hiddenOffset + (peekedOffset - hiddenOffset) * eff;
                    _peekShiftTransform.Y = Math.Sin(_time * 1.2) * 2.0; // parallel to left edge only
                    Clip = new RectangleGeometry(new Rect(-40, -40, borderX + 40, 320));
                }
            }
            else
            {
                _peekShiftTransform.X = 0;
                _peekShiftTransform.Y = 0;
                Clip = null;
                if (_isPerching && !_isDragging && !_isAirborne)
                {
                    _groundShadow.Opacity = 0.0;
                    sx = 1.0;
                    sy = 1.0 + breath * 0.010;
                    ty = 0.0;
                    rot = 0.0;
                }
                else
                {
                    double airFactor = (_isDragging || _isAirborne) ? 0.52 : Math.Max(0.45, 1.0 + ty / 85.0);
                    _shadowScale.ScaleX = airFactor;
                    _shadowScale.ScaleY = airFactor;
                    _groundShadow.Opacity = (_isDragging || _isAirborne) ? 0.22 : (0.82 * airFactor);
                }
            }

            // Update unlockable affection-level accessories
            bool showAcc = _showAccessory && _peekEdge == PeekEdge.None && !_isDragging && _mood != PetMood.Offline;
            _lv2Star.Visibility = (showAcc && _affectionLevel >= 2) ? Visibility.Visible : Visibility.Collapsed;
            _lv3Charm.Visibility = (showAcc && _affectionLevel >= 3) ? Visibility.Visible : Visibility.Collapsed;
            _lv4Halo.Visibility = (showAcc && _affectionLevel >= 4) ? Visibility.Visible : Visibility.Collapsed;
            if (showAcc)
            {
                if (_affectionLevel >= 2)
                {
                    SetTop(_lv2Star, 24.0 + Math.Sin(_time * 2.8) * 4.5);
                    _lv2Star.Opacity = 0.72 + 0.28 * Math.Sin(_time * 4.2);
                }
                if (_affectionLevel >= 3)
                {
                    SetTop(_lv3Charm, 34.0 + Math.Sin(_time * 2.3 + 1.4) * 4.0);
                    _lv3Charm.Opacity = 0.88;
                }
                if (_affectionLevel >= 4)
                {
                    SetTop(_lv4Halo, 3.0 + Math.Sin(_time * 2.0) * 2.5);
                    _lv4Halo.Opacity = 0.68 + 0.25 * Math.Sin(_time * 3.1);
                }
            }

            _scaleTransform.ScaleX = sx;
            _scaleTransform.ScaleY = sy;
            _skewTransform.AngleX = (_peekEdge == PeekEdge.None) ? _skewCurrent : 0.0;
            _moveTransform.Y = (_peekEdge == PeekEdge.None) ? ty : 0.0;
            _rotateTransform.Angle = rot;
            _spriteRig.Opacity = rigOpacity;

            EmitAmbientParticles(dt);
            UpdateParticles(dt);
        }

        private string ResolveSpriteKey(double dt)
        {
            if (_isDragging || _isAirborne) { ResetVideoSeq(); return "dragged"; }
            if (_mood == PetMood.Hissing) { ResetVideoSeq(); return "hissing"; }

            // Dedicated sneaky edge-gripping sprites when peeking from behind AGY window border!
            if (_peekEdge != PeekEdge.None)
            {
                ResetVideoSeq();
                if (_peekEdge == PeekEdge.Top && _sprites.ContainsKey("peek_top")) return "peek_top";
                if (_peekEdge == PeekEdge.Right && _sprites.ContainsKey("peek_right")) return "peek_right";
                if (_peekEdge == PeekEdge.Left && _sprites.ContainsKey("peek_left")) return "peek_left";
                if (_peekShyDip > 0.08 || _peekCursorHide > 0.25) return "shy";
                return (_blinkRemain > 0 && _sprites.ContainsKey("idle_blink")) ? "idle_blink" : "idle";
            }

            // Determine desired high-FPS video sequence (Intro -> Loop -> Outro)
            string desiredSeq = "";
            int desiredCount = 0;
            double desiredFps = 16.0;

            if (_action == ActionOverlay.DanceShow && _danceFrameCount >= 2)
            {
                desiredSeq = "dance_";
                desiredCount = _danceFrameCount;
                desiredFps = 16.5;
            }
            else if ((_action == ActionOverlay.Petting || _action == ActionOverlay.SpinJump) && _happyAnimCount >= 2)
            {
                desiredSeq = "happy_anim_";
                desiredCount = _happyAnimCount;
                desiredFps = 17.5;
            }
            else if (_action == ActionOverlay.None && !_isPerching)
            {
                if (_mood == PetMood.Happy && _happyAnimCount >= 2)
                {
                    desiredSeq = "happy_anim_";
                    desiredCount = _happyAnimCount;
                    desiredFps = 17.5;
                }
                else if ((_mood == PetMood.Coding || _mood == PetMood.RunningCommand) && _codingAnimCount >= 2)
                {
                    desiredSeq = "coding_anim_";
                    desiredCount = _codingAnimCount;
                    desiredFps = 18.0;
                }
                else if ((_mood == PetMood.Sleepy || _mood == PetMood.Offline) && _sleepyAnimCount >= 2)
                {
                    desiredSeq = "sleepy_anim_";
                    desiredCount = _sleepyAnimCount;
                    desiredFps = 14.5;
                }
                else if (_mood == PetMood.Idle && _musicDanceActive && _danceFrameCount >= 2)
                {
                    desiredSeq = "dance_";
                    desiredCount = _danceFrameCount;
                    desiredFps = 14.5 + Math.Min(1.0, _musicPeak * 1.6) * 5.5;
                }
            }

            // 3-phase Video Sequence State Machine: Intro (0..loopStart) -> Loop (loopStart..N-1) -> Outro (unwind back to 0)
            if (!string.IsNullOrEmpty(_activeSeqPrefix))
            {
                if (desiredSeq == _activeSeqPrefix)
                {
                    _seqOutro = false;
                    int loopStart = Math.Min(6, Math.Max(1, _activeSeqCount - 2));
                    int maxIdx = _activeSeqCount - 1;
                    _seqFrame += dt * desiredFps * _seqDir;
                    if (!_seqInLoop)
                    {
                        if (_seqFrame >= loopStart)
                        {
                            _seqInLoop = true;
                        }
                    }
                    if (_seqInLoop)
                    {
                        if (_seqFrame >= maxIdx) { _seqFrame = maxIdx; _seqDir = -1; }
                        else if (_seqFrame <= loopStart) { _seqFrame = loopStart; _seqDir = 1; }
                    }
                    int fi = Math.Max(0, Math.Min(maxIdx, (int)Math.Round(_seqFrame)));
                    return string.Format("{0}{1:D2}", _activeSeqPrefix, fi + 1);
                }
                else
                {
                    // Play smooth Outro (收势) unwinding back down to frame 0 before exiting!
                    _seqOutro = true;
                    _seqFrame -= dt * 24.0;
                    if (_seqFrame > 0.15)
                    {
                        int fi = Math.Max(0, Math.Min(_activeSeqCount - 1, (int)Math.Round(_seqFrame)));
                        return string.Format("{0}{1:D2}", _activeSeqPrefix, fi + 1);
                    }
                    // Reached neutral frame 0 -> hand off cleanly with silky 0.22s crossfade!
                    ResetVideoSeq();
                    _crossfadeDuration = 0.22;
                }
            }

            if (!string.IsNullOrEmpty(desiredSeq))
            {
                // Start clean Intro (起势) from frame 0 with silky 0.22s crossfade!
                _activeSeqPrefix = desiredSeq;
                _activeSeqCount = desiredCount;
                _seqFrame = 0.0;
                _seqDir = 1;
                _seqInLoop = false;
                _seqOutro = false;
                _crossfadeDuration = 0.22;
                return desiredSeq + "01";
            }

            _crossfadeDuration = 0.14;

            switch (_action)
            {
                case ActionOverlay.Petting:
                case ActionOverlay.SpinJump:
                    return (_actionVariant == 1 && _sprites.ContainsKey("happy_2")) ? "happy_2" : "happy";
                case ActionOverlay.ShyPoke:
                    return "shy";
                case ActionOverlay.Startled:
                    return "startled";
                case ActionOverlay.EatingSnack:
                    // Pick either blue fish cookie or golden taiyaki consistently for the whole bite (never flash between them!)
                    return (_actionVariant == 1 && _sprites.ContainsKey("eating_2")) ? "eating_2" : "eating";
                case ActionOverlay.FullRefuse:
                    return "full";
                case ActionOverlay.StretchWake:
                    return "stretch";
                case ActionOverlay.Dizzy:
                    return "dizzy";
                case ActionOverlay.CuriousLook:
                    return "searching";
                case ActionOverlay.HoldNote:
                    return _sprites.ContainsKey("note") ? "note" : "happy";
                case ActionOverlay.GamingChill:
                    return _sprites.ContainsKey("gaming") ? "gaming" : "happy";
                case ActionOverlay.OverloadWarn:
                    return _sprites.ContainsKey("overload") ? "overload" : "startled";
                case ActionOverlay.DanceShow:
                    return _sprites.ContainsKey("music") ? "music" : "happy";
                case ActionOverlay.Walking:
                    if (_walkDir > 0)
                    {
                        _walkPhase += dt * (_walkRightCount >= 4 ? 6.2 : 4.8);
                        int frameIdx = (((int)_walkPhase) % _walkRightCount) + 1;
                        return "walk_r" + frameIdx;
                    }
                    else
                    {
                        _walkPhase += dt * (_walkLeftCount >= 4 ? 6.2 : 4.8);
                        int frameIdx = (((int)_walkPhase) % _walkLeftCount) + 1;
                        return "walk_l" + frameIdx;
                    }
            }

            if (_isPerching && (_mood == PetMood.Idle || _mood == PetMood.Thinking) && _sprites.ContainsKey("perch"))
            {
                return "perch";
            }

            switch (_mood)
            {
                case PetMood.Happy:
                    return (_moodVariant == 1 && _sprites.ContainsKey("happy_2")) ? "happy_2" : "happy";
                case PetMood.Coding:
                case PetMood.RunningCommand:
                    return (_moodVariant == 1 && _sprites.ContainsKey("coding_2")) ? "coding_2" : "coding";
                case PetMood.Searching:
                    return "searching";
                case PetMood.Thinking:
                case PetMood.Worried:
                    return "thinking";
                case PetMood.WaitingConfirm:
                    return _sprites.ContainsKey("note") ? "note" : "startled";
                case PetMood.Sleepy:
                case PetMood.Offline:
                    return (((int)(_time / 2.6)) % 2 == 1 && _sprites.ContainsKey("sleepy_2")) ? "sleepy_2" : "sleepy";
                default:
                    if (_musicDanceActive && _sprites.ContainsKey("music")) return "music";
                    if (_idleAnimCount >= 2)
                    {
                        _loopAnimPhase += dt * 15.0;
                        return ResolvePingPongKey("idle_anim_", _idleAnimCount, _loopAnimPhase);
                    }
                    return (_blinkRemain > 0 && _sprites.ContainsKey("idle_blink")) ? "idle_blink" : "idle";
            }
        }

        private void ResetVideoSeq()
        {
            _activeSeqPrefix = "";
            _activeSeqCount = 0;
            _seqFrame = 0.0;
            _seqDir = 1;
            _seqInLoop = false;
            _seqOutro = false;
        }

        private static bool SameSeqPrefix(string a, string b, string prefix)
        {
            return a.StartsWith(prefix, StringComparison.Ordinal) && b.StartsWith(prefix, StringComparison.Ordinal);
        }

        private string ResolvePingPongDanceKey()
        {
            return ResolvePingPongKey("dance_", _danceFrameCount, _dancePhase);
        }

        private static string ResolvePingPongKey(string prefix, int count, double phase)
        {
            int period = Math.Max(1, (count - 1) * 2);
            int pos = ((int)phase) % period;
            int idx = (pos < count) ? pos : (period - pos);
            return string.Format("{0}{1:D2}", prefix, idx + 1);
        }

        private void EmitAmbientParticles(double dt)
        {
            _fxTimer += dt;
            if ((_mood == PetMood.Sleepy || _mood == PetMood.Offline) && _fxTimer > 1.45)
            {
                _fxTimer = 0;
                EmitParticle(ParticleKind.SleepZ, 165, 56, 8, -22, 0, 1.25);
            }
            else if (_mood == PetMood.Thinking && _fxTimer > 1.05)
            {
                _fxTimer = 0;
                EmitParticle(ParticleKind.Sparkle, 76 + _rng.Next(0, 92), 34, (_rng.NextDouble() - 0.5) * 18, -26, 0, 1.1);
            }
            else if (_mood == PetMood.Coding && _fxTimer > 0.55)
            {
                _fxTimer = 0;
                EmitParticle(ParticleKind.CodeGlyph, 80 + _rng.Next(0, 88), 146, (_rng.NextDouble() - 0.5) * 24, -32, 0, 1.05);
            }
            else if (_mood == PetMood.RunningCommand && _fxTimer > 0.5)
            {
                _fxTimer = 0;
                EmitParticle(ParticleKind.TerminalGlyph, 80 + _rng.Next(0, 88), 144, (_rng.NextDouble() - 0.5) * 24, -32, 0, 1.05);
            }
            else if ((_mood == PetMood.Happy || _action == ActionOverlay.Petting || _action == ActionOverlay.EatingSnack) && _fxTimer > 0.68)
            {
                _fxTimer = 0;
                EmitParticle(ParticleKind.Heart, 76 + _rng.Next(0, 92), 36, (_rng.NextDouble() - 0.5) * 22, -28, 0, 1.1);
            }
            else if (_mood == PetMood.Hissing && _fxTimer > 0.68)
            {
                _fxTimer = 0;
                EmitParticle(ParticleKind.AngerVein, 158 + _rng.Next(-16, 16), 36, (_rng.NextDouble() - 0.5) * 18, -30, 0, 1.0);
            }
            else if (_mood == PetMood.WaitingConfirm && _fxTimer > 0.72)
            {
                _fxTimer = 0;
                EmitParticle(ParticleKind.Exclaim, 86 + _rng.Next(0, 68), 30, (_rng.NextDouble() - 0.5) * 16, -34, 0, 1.05);
            }
            else if (_action == ActionOverlay.Dizzy && _fxTimer > 0.55)
            {
                _fxTimer = 0;
                EmitParticle(ParticleKind.DizzyStar, 86 + _rng.Next(0, 68), 30, (_rng.NextDouble() - 0.5) * 28, -22, 0, 0.95);
            }
        }

        private void EmitBurst(ParticleKind kind, int count)
        {
            for (int i = 0; i < count; i++)
            {
                double x = 74 + _rng.Next(0, 94);
                double y = 32 + _rng.Next(0, 32);
                double vx = (_rng.NextDouble() - 0.5) * 46.0;
                double vy = -28.0 - _rng.NextDouble() * 32.0;
                EmitParticle(kind, x, y, vx, vy, 0, 1.05 + _rng.NextDouble() * 0.35);
            }
        }

        // True full-color vector particles (no monochrome WPF emoji bug!)
        private void EmitParticle(ParticleKind kind, double x, double y, double vx, double vy, double gravity, double maxLife)
        {
            if (_particles.Count > 18) return;
            UIElement vis = CreateParticleVisual(kind);
            SetLeft(vis, x);
            SetTop(vis, y);
            _fxLayer.Children.Add(vis);

            ParticleItem p = new ParticleItem
            {
                Visual = vis,
                X = x,
                Y = y,
                Vx = vx,
                Vy = vy,
                Gravity = gravity,
                Life = 0,
                MaxLife = maxLife
            };
            _particles.Add(p);
        }

        private UIElement CreateParticleVisual(ParticleKind kind)
        {
            switch (kind)
            {
                case ParticleKind.Heart:
                {
                    System.Windows.Shapes.Path p = new System.Windows.Shapes.Path();
                    p.Data = Geometry.Parse("M 9,3 C 6,-1 0,1 0,6 C 0,11 9,16 9,16 C 9,16 18,11 18,6 C 18,1 12,-1 9,3 Z");
                    p.Fill = new LinearGradientBrush(Color.FromRgb(255, 145, 195), Color.FromRgb(255, 86, 152), 90);
                    p.Stroke = new SolidColorBrush(Color.FromRgb(165, 52, 108));
                    p.StrokeThickness = 1.0;
                    return p;
                }
                case ParticleKind.Sparkle:
                case ParticleKind.DizzyStar:
                {
                    System.Windows.Shapes.Path p = new System.Windows.Shapes.Path();
                    p.Data = Geometry.Parse("M 9,0 Q 10.5,7.5 18,9 Q 10.5,10.5 9,18 Q 7.5,10.5 0,9 Q 7.5,7.5 9,0 Z");
                    Color c1 = (kind == ParticleKind.DizzyStar) ? Color.FromRgb(255, 232, 120) : Color.FromRgb(142, 196, 255);
                    Color c2 = (kind == ParticleKind.DizzyStar) ? Color.FromRgb(255, 172, 92) : Color.FromRgb(196, 138, 255);
                    p.Fill = new LinearGradientBrush(c1, c2, 45);
                    p.Stroke = new SolidColorBrush(Color.FromRgb(110, 92, 165));
                    p.StrokeThickness = 0.9;
                    return p;
                }
                case ParticleKind.FishCookie:
                {
                    Canvas c = new Canvas { Width = 24, Height = 16 };
                    System.Windows.Shapes.Path body = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M 2,8 Q 9,0 17,6 L 23,2 L 21,8 L 23,14 L 17,10 Q 9,16 2,8 Z"),
                        Fill = new LinearGradientBrush(Color.FromRgb(162, 214, 255), Color.FromRgb(118, 178, 248), 90),
                        Stroke = new SolidColorBrush(Color.FromRgb(78, 96, 152)),
                        StrokeThickness = 1.3
                    };
                    Ellipse eye = new Ellipse { Width = 2.6, Height = 2.6, Fill = new SolidColorBrush(Color.FromRgb(58, 66, 112)) };
                    SetLeft(eye, 6); SetTop(eye, 6.2);
                    c.Children.Add(body);
                    c.Children.Add(eye);
                    return c;
                }
                case ParticleKind.AngerVein:
                {
                    System.Windows.Shapes.Path p = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M 6,1 L 6,6 L 1,6 M 12,1 L 12,6 L 17,6 M 1,12 L 6,12 L 6,17 M 17,12 L 12,12 L 12,17"),
                        Stroke = new SolidColorBrush(Color.FromRgb(255, 76, 98)),
                        StrokeThickness = 2.5,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    };
                    return p;
                }
                case ParticleKind.MusicNote:
                    return CreateStyledText("♪", Color.FromRgb(192, 150, 255), 16);
                case ParticleKind.SleepZ:
                    return CreateStyledText("Zzz", Color.FromRgb(162, 186, 255), 13);
                case ParticleKind.CodeGlyph:
                {
                    string[] g = new string[] { "{ }", "</>", "01" };
                    return CreateStyledText(g[_rng.Next(g.Length)], Color.FromRgb(118, 212, 255), 13);
                }
                case ParticleKind.TerminalGlyph:
                {
                    string[] g = new string[] { ">_", ">>", "OK" };
                    return CreateStyledText(g[_rng.Next(g.Length)], Color.FromRgb(110, 240, 198), 13);
                }
                case ParticleKind.FootDust:
                {
                    Canvas puff = new Canvas { Width = 18, Height = 12 };
                    Ellipse e1 = new Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush(Color.FromArgb(190, 232, 224, 255)) };
                    Ellipse e2 = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromArgb(165, 255, 255, 255)) };
                    SetLeft(e1, 2); SetTop(e1, 2);
                    SetLeft(e2, 9); SetTop(e2, 4);
                    puff.Children.Add(e1);
                    puff.Children.Add(e2);
                    return puff;
                }
                default:
                    return CreateStyledText("!", Color.FromRgb(255, 130, 155), 17);
            }
        }

        private static UIElement CreateStyledText(string text, Color color, double size)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(3, 0, 3, 0),
                Background = new SolidColorBrush(Color.FromArgb(145, 28, 26, 54))
            };
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontSize = size,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(color)
            };
            b.Child = tb;
            return b;
        }

        private void UpdateParticles(double dt)
        {
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                ParticleItem p = _particles[i];
                p.Life += dt;
                if (p.Life >= p.MaxLife)
                {
                    _fxLayer.Children.Remove(p.Visual);
                    _particles.RemoveAt(i);
                    continue;
                }
                p.Vy += p.Gravity * dt;
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                SetLeft(p.Visual, p.X);
                SetTop(p.Visual, p.Y);
                p.Visual.Opacity = Math.Max(0.0, 1.0 - Math.Pow(p.Life / p.MaxLife, 1.6));
            }
        }
    }
}
