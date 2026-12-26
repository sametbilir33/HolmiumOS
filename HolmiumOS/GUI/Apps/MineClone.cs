using System;
using System.IO;
using System.Drawing;
using System.Runtime.CompilerServices;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class MineClone : AppBase
    {
        private VoxelView? _view;

        public MineClone() : base("MineClone") { }

        public override void Load()
        {
            if (Window == null) return;

            _view = new VoxelView(10, 10, 640, 400);
            Window.AddControl(_view);
            Init.MarkSceneDirty();
        }

        public override void Update()
        {
            if (_view == null || Window == null) return;

            bool usable = Window.Active && !Window.IsMinimized && !Window.IsClosing && !Taskbar.MenuOpen && !UserManager.IsLocked;

            if (!usable) _view.Release();

            int screenX = Window.X + _view.X;
            int screenY = Window.Y + Window.TitleBarHeight + Window.ContentTop + _view.Y;

            _view.Tick(screenX, screenY);
        }

        public override void Close() => _view?.Release();

        public override bool OnKeyDown(KeyEvent e) => _view != null && _view.HandleKey(e.Key);
    }

    public class VoxelView : Control
    {
        private const int RW = 240;
        private const int RH = 150;

        private const int SX = 32;
        private const int SY = 16;
        private const int SZ = 32;
        private const int WorldCount = SX * SY * SZ;

        private const byte BlockGrass = 1;
        private const byte BlockDirt = 2;
        private const byte BlockStone = 3;
        private const byte BlockWood = 4;
        private const byte BlockLeaves = 5;

        private const float ViewDist = 26f;
        private const float InvViewDistSq = 1f / (ViewDist * ViewDist);
        private const float Eye = 1.6f;
        private const float Radius = 0.25f;

        private const float Speed = 3.5f;
        private const float Gravity = 18f;
        private const float JumpSpeed = 6.5f;
        private const float MouseSens = 0.006f;

        private const long FirstHoldMs = 520;
        private const long RepeatHoldMs = 150;

        private const int MaxTransHits = 8;

        // Yüz bit bayrakları (Face culling)
        private const byte FacePosX = 1 << 0; // +X
        private const byte FaceNegX = 1 << 1; // -X
        private const byte FacePosY = 1 << 2; // +Y (üst)
        private const byte FaceNegY = 1 << 3; // -Y (alt)
        private const byte FacePosZ = 1 << 4; // +Z
        private const byte FaceNegZ = 1 << 5; // -Z

        private readonly byte[] _world = new byte[WorldCount];
        private readonly byte[] _faceMask = new byte[WorldCount];
        private readonly int[] _pixels = new int[RW * RH];

        private int[] _frame = Array.Empty<int>();
        private int _frameW;
        private int _frameH;

        // PNG textures (RGB + Alpha)
        private readonly int[][] _textures = new int[6][];
        private readonly byte[][] _textureAlpha = new byte[6][];
        private readonly int[] _textureW = new int[6];
        private readonly int[] _textureH = new int[6];
        private readonly int[] _textureMaskX = new int[6];
        private readonly int[] _textureMaskY = new int[6];
        private readonly bool[] _texturePow2 = new bool[6];

        // Önceden hesaplanmış gökyüzü gradyanı
        private readonly int[] _skyRow = new int[RH];

        public int WorldSeed { get; private set; }

        private float _px = 16.5f;
        private float _py;
        private float _pz = 16.5f;
        private float _feet;
        private float _vy;
        private float _yaw;
        private float _pitch = -0.25f;

        private byte _selected = BlockGrass;

        private bool _dirty = true;
        private bool _onGround;
        private bool _captured;
        private bool _autoWalk;
        private bool _centering;

        private bool _wasLeft;
        private bool _wasRight;

        private long _last = AnimationTiming.NowMs;
        private readonly long[] _held = new long[4];

        private static readonly int[] Palette =
        {
            0,
            0x2FA88A,
            0xB5613F,
            0x6F7894,
            0x6B4A78,
            0xE8913C
        };

        public VoxelView(int x, int y, int w, int h, int? seed = null) : base(x, y, w, h)
        {
            WorldSeed = seed ?? (int)(AnimationTiming.NowMs & 0x7FFFFFFF);

            BuildSkyLut();
            LoadTextures();
            Generate();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsTransparentBlock(byte b) => b == BlockLeaves;

        private void BuildSkyLut()
        {
            for (int j = 0; j < RH; j++)
                _skyRow[j] = Mix(0x2B2D5C, 0xF2A88B, j * 16 / RH);
        }

        // =========================================
        // PNG TEXTURE LOADER (WITH ALPHA)
        // =========================================

        private void LoadTextures()
        {
            string[] files =
            {
                "",
                Init.ResourcePath("Resources/MineClone/grass.png"),
                Init.ResourcePath("Resources/MineClone/dirt.png"),
                Init.ResourcePath("Resources/MineClone/stone.png"),
                Init.ResourcePath("Resources/MineClone/wood.png"),
                Init.ResourcePath("Resources/MineClone/leaves.png")
            };

            for (int i = 1; i < files.Length; i++)
            {
                try
                {
                    if (string.IsNullOrEmpty(files[i]) || !File.Exists(files[i]))
                        continue;

                    using FileStream stream = new FileStream(files[i], FileMode.Open, FileAccess.Read, FileShare.Read);
                    Png png = new Png(stream);
                    Canvas textureCanvas = new Canvas(png.Width, png.Height);
                    textureCanvas.Clear(Color.Transparent);
                    textureCanvas.DrawImage(png, 0, 0);

                    int w = png.Width;
                    int h = png.Height;
                    int[] data = new int[w * h];
                    byte[] alpha = new byte[w * h];

                    for (int y = 0; y < h; y++)
                    {
                        int rowOffset = y * w;
                        for (int x = 0; x < w; x++)
                        {
                            Color color = textureCanvas.GetPointColor(x, y);
                            data[rowOffset + x] = color.ToArgb() & 0x00FFFFFF;
                            alpha[rowOffset + x] = color.A;
                        }
                    }

                    _textureW[i] = w;
                    _textureH[i] = h;
                    _textures[i] = data;
                    _textureAlpha[i] = alpha;

                    bool pow2 = (w > 0 && (w & (w - 1)) == 0) && (h > 0 && (h & (h - 1)) == 0);
                    _texturePow2[i] = pow2;
                    _textureMaskX[i] = w - 1;
                    _textureMaskY[i] = h - 1;
                }
                catch
                {
                    _textures[i] = null!;
                    _textureAlpha[i] = null!;
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SampleTextureRgba(byte block, float u, float v, out int rgb, out byte alpha)
        {
            int[]? tex = _textures[block];
            byte[]? texA = _textureAlpha[block];

            if (tex == null || texA == null)
            {
                rgb = Palette[block];
                alpha = 255;
                return;
            }

            u -= MathF.Floor(u);
            v -= MathF.Floor(v);

            int w = _textureW[block];
            int h = _textureH[block];

            int x, y;
            if (_texturePow2[block])
            {
                x = ((int)(u * w)) & _textureMaskX[block];
                y = ((int)(v * h)) & _textureMaskY[block];
            }
            else
            {
                x = Math.Clamp((int)(u * w), 0, w - 1);
                y = Math.Clamp((int)(v * h), 0, h - 1);
            }

            int idx = y * w + x;
            rgb = tex[idx];
            alpha = texA[idx];
        }

        // =========================================
        // WORLD & FACE CULLING
        // =========================================

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Index(int x, int y, int z) => x + SX * (z + SZ * y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool Inside(int x, int y, int z) =>
            (uint)x < SX && (uint)y < SY && (uint)z < SZ;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte Get(int x, int y, int z) =>
            Inside(x, y, z) ? _world[Index(x, y, z)] : (byte)0;

        private void SetBlockAndUpdateFaces(int x, int y, int z, byte b)
        {
            if (!Inside(x, y, z)) return;

            _world[Index(x, y, z)] = b;

            int minX = Math.Max(0, x - 1);
            int maxX = Math.Min(SX - 1, x + 1);
            int minY = Math.Max(0, y - 1);
            int maxY = Math.Min(SY - 1, y + 1);
            int minZ = Math.Max(0, z - 1);
            int maxZ = Math.Min(SZ - 1, z + 1);

            for (int iy = minY; iy <= maxY; iy++)
                for (int iz = minZ; iz <= maxZ; iz++)
                    for (int ix = minX; ix <= maxX; ix++)
                        UpdateFaceMaskAt(ix, iy, iz);
        }

        private void RebuildAllFaceMasks()
        {
            for (int y = 0; y < SY; y++)
                for (int z = 0; z < SZ; z++)
                    for (int x = 0; x < SX; x++)
                        UpdateFaceMaskAt(x, y, z);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool OccludesFace(byte neighborBlock)
        {
            return neighborBlock != 0 && !IsTransparentBlock(neighborBlock);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void UpdateFaceMaskAt(int x, int y, int z)
        {
            int idx = Index(x, y, z);
            byte self = _world[idx];
            if (self == 0)
            {
                _faceMask[idx] = 0;
                return;
            }

            bool selfTrans = IsTransparentBlock(self);
            byte mask = 0;

            bool CheckNeighbor(int nx, int ny, int nz)
            {
                if (!Inside(nx, ny, nz)) return true;
                byte nb = _world[Index(nx, ny, nz)];
                if (nb == 0) return true;
                if (!selfTrans && IsTransparentBlock(nb)) return true;
                return false;
            }

            if (CheckNeighbor(x + 1, y, z)) mask |= FacePosX;
            if (CheckNeighbor(x - 1, y, z)) mask |= FaceNegX;
            if (CheckNeighbor(x, y + 1, z)) mask |= FacePosY;
            if (CheckNeighbor(x, y - 1, z)) mask |= FaceNegY;
            if (CheckNeighbor(x, y, z + 1)) mask |= FacePosZ;
            if (CheckNeighbor(x, y, z - 1)) mask |= FaceNegZ;

            _faceMask[idx] = mask;
        }

        private void Generate()
        {
            Array.Clear(_world, 0, _world.Length);
            Array.Clear(_faceMask, 0, _faceMask.Length);

            Random random = new Random(WorldSeed);

            int[,] heights = new int[SX, SZ];
            int[,] smooth = new int[SX, SZ];

            for (int x = 0; x < SX; x++)
            {
                for (int z = 0; z < SZ; z++)
                {
                    int h = (int)(5f + 2f * MathF.Sin(x * 0.33f) + 1.6f * MathF.Cos(z * 0.27f));
                    h += random.Next(-2, 3);
                    heights[x, z] = Math.Clamp(h, 3, SY - 7);
                }
            }

            for (int x = 0; x < SX; x++)
            {
                for (int z = 0; z < SZ; z++)
                {
                    int total = heights[x, z] * 2;
                    int count = 2;

                    if (x > 0) { total += heights[x - 1, z]; count++; }
                    if (x < SX - 1) { total += heights[x + 1, z]; count++; }
                    if (z > 0) { total += heights[x, z - 1]; count++; }
                    if (z < SZ - 1) { total += heights[x, z + 1]; count++; }

                    smooth[x, z] = total / count;
                }
            }

            for (int x = 0; x < SX; x++)
            {
                for (int z = 0; z < SZ; z++)
                {
                    int h = smooth[x, z];
                    for (int y = 0; y < h; y++)
                    {
                        byte block = y == h - 1 ? BlockGrass : y >= h - 3 ? BlockDirt : BlockStone;
                        _world[Index(x, y, z)] = block;
                    }
                }
            }

            int treeCount = random.Next(5, 11);
            for (int t = 0; t < treeCount; t++)
            {
                int x = random.Next(3, SX - 3);
                int z = random.Next(3, SZ - 3);

                if (Math.Abs(x - 16) < 3 && Math.Abs(z - 16) < 3)
                    continue;

                int ground = Ground(x, z);
                int treeHeight = random.Next(3, 6);

                for (int dy = 0; dy < treeHeight; dy++)
                    if (Inside(x, ground + dy, z)) _world[Index(x, ground + dy, z)] = BlockWood;

                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        for (int dy = treeHeight - 1; dy <= treeHeight + 2; dy++)
                        {
                            if (Math.Abs(dx) + Math.Abs(dz) + Math.Abs(dy - treeHeight) <= 3 &&
                                Inside(x + dx, ground + dy, z + dz))
                            {
                                int li = Index(x + dx, ground + dy, z + dz);
                                if (_world[li] == 0)
                                    _world[li] = BlockLeaves;
                            }
                        }
                    }
                }
            }

            RebuildAllFaceMasks();

            _feet = Ground(16, 16);
            _py = _feet + Eye;
            _dirty = true;
        }

        private int Ground(int x, int z)
        {
            int y = SY - 1;
            while (y > 0 && Get(x, y - 1, z) == 0)
                y--;
            return y;
        }

        // =========================================
        // INPUT
        // =========================================

        public override void Click()
        {
            if (_captured) return;

            _captured = true;
            _centering = true;
            _wasLeft = true;
            _wasRight = MouseManager.RightButton;

            CursorManager.Hidden = true;
            _dirty = true;
        }

        public void Release()
        {
            if (!_captured) return;

            _captured = false;
            _autoWalk = false;

            Array.Clear(_held, 0, _held.Length);

            CursorManager.Hidden = false;
            _dirty = true;
        }

        public bool HandleKey(Key key)
        {
            switch (key)
            {
                case Key.W: _autoWalk = false; Hold(0); break;
                case Key.S: _autoWalk = false; Hold(1); break;
                case Key.A: Hold(2); break;
                case Key.D: Hold(3); break;
                case Key.R: _autoWalk = !_autoWalk; break;
                case Key.Spacebar: if (_onGround) _vy = JumpSpeed; break;
                case Key.LeftArrow: Look(-0.12f, 0); break;
                case Key.RightArrow: Look(0.12f, 0); break;
                case Key.UpArrow: Look(0, 0.12f); break;
                case Key.DownArrow: Look(0, -0.12f); break;
                case Key.Q: Edit(false); break;
                case Key.E: Edit(true); break;
                case Key.D1: case Key.Num1: _selected = BlockGrass; _dirty = true; break;
                case Key.D2: case Key.Num2: _selected = BlockDirt; _dirty = true; break;
                case Key.D3: case Key.Num3: _selected = BlockStone; _dirty = true; break;
                case Key.D4: case Key.Num4: _selected = BlockWood; _dirty = true; break;
                case Key.D5: case Key.Num5: _selected = BlockLeaves; _dirty = true; break;
                case Key.Escape: Release(); break;
                default: return false;
            }
            return true;
        }

        private void Hold(int i)
        {
            long now = AnimationTiming.NowMs;
            _held[i] = now + (now < _held[i] ? RepeatHoldMs : FirstHoldMs);
            _held[i ^ 1] = 0;
        }

        private void Look(float yaw, float pitch)
        {
            _yaw += yaw;
            _pitch = Math.Clamp(_pitch + pitch, -1.3f, 1.3f);
            _dirty = true;
        }

        // =========================================
        // GAME LOOP
        // =========================================

        public void Tick(int screenX, int screenY)
        {
            long now = AnimationTiming.NowMs;
            if (now - _last < 30) return;

            float dt = Math.Min(0.1f, (now - _last) / 1000f);
            _last = now;

            if (_captured)
            {
                int cx = screenX + Width / 2;
                int cy = screenY + Height / 2;

                int mx = MouseManager.X - cx;
                int my = MouseManager.Y - cy;

                if (_centering || mx != 0 || my != 0)
                {
                    if (!_centering)
                        Look(mx * MouseSens, -my * MouseSens);

                    MouseManager.SetPosition(cx, cy);
                    _centering = false;
                }

                bool left = MouseManager.LeftButton;
                bool right = MouseManager.RightButton;

                if (left && !_wasLeft) Edit(false);
                if (right && !_wasRight) Edit(true);

                _wasLeft = left;
                _wasRight = right;
            }

            Physics(now, dt);

            if (_dirty)
            {
                Render();
                Scale();
                Init.MarkDirtyRect(screenX, screenY, Width, Height);
            }
        }

        // =========================================
        // PHYSICS
        // =========================================

        private bool Solid(int x, int y, int z)
        {
            if (x < 0 || x >= SX || z < 0 || z >= SZ || y < 0)
                return true;
            return Get(x, y, z) != 0;
        }

        private bool Collides(float x, float feet, float z)
        {
            int minX = (int)MathF.Floor(x - Radius);
            int maxX = (int)MathF.Floor(x + Radius);
            int minZ = (int)MathF.Floor(z - Radius);
            int maxZ = (int)MathF.Floor(z + Radius);
            int minY = (int)MathF.Floor(feet);
            int maxY = (int)MathF.Floor(feet + 1.7f);

            for (int bx = minX; bx <= maxX; bx++)
                for (int bz = minZ; bz <= maxZ; bz++)
                    for (int by = minY; by <= maxY; by++)
                        if (Solid(bx, by, bz))
                            return true;
            return false;
        }

        private void Physics(long now, float dt)
        {
            float forward = (_autoWalk || now < _held[0] ? 1 : 0) - (now < _held[1] ? 1 : 0);
            float side = (now < _held[3] ? 1 : 0) - (now < _held[2] ? 1 : 0);

            float oldX = _px;
            float oldFeet = _feet;
            float oldZ = _pz;

            if (forward != 0 || side != 0)
            {
                float step = Speed * dt / MathF.Sqrt(forward * forward + side * side);
                float dx = (MathF.Sin(_yaw) * forward + MathF.Cos(_yaw) * side) * step;
                float dz = (MathF.Cos(_yaw) * forward - MathF.Sin(_yaw) * side) * step;

                TryMove(dx, 0);
                TryMove(0, dz);
            }

            _vy = Math.Max(-9f, _vy - Gravity * dt);
            float next = _feet + _vy * dt;
            _onGround = false;

            if (!Collides(_px, next, _pz))
            {
                _feet = next;
            }
            else
            {
                if (_vy < 0)
                {
                    _feet = MathF.Floor(_feet + 0.001f);
                    _onGround = true;
                }
                _vy = 0;
            }

            _py = _feet + Eye;

            if (_px != oldX || _pz != oldZ || MathF.Abs(_feet - oldFeet) > 0.001f)
                _dirty = true;
        }

        private void TryMove(float dx, float dz)
        {
            if (dx == 0 && dz == 0) return;

            if (!Collides(_px + dx, _feet, _pz + dz))
            {
                _px += dx;
                _pz += dz;
            }
            else if (_onGround && !Collides(_px + dx, _feet + 1.05f, _pz + dz))
            {
                _vy = JumpSpeed;
                _onGround = false;
            }
        }

        // =========================================
        // RAYCASTING (MULTI-LAYER TRANSPARENCY)
        // =========================================

        private struct Hit
        {
            public byte Block;
            public byte Face;
            public int X;
            public int Y;
            public int Z;
            public int PrevX;
            public int PrevY;
            public int PrevZ;
            public int Axis;
            public float Dist;
        }

        private Hit CastSingle(float dx, float dy, float dz, float max)
        {
            Hit h = default;

            int x = (int)MathF.Floor(_px);
            int y = (int)MathF.Floor(_py);
            int z = (int)MathF.Floor(_pz);

            int sx = dx < 0 ? -1 : 1;
            int sy = dy < 0 ? -1 : 1;
            int sz = dz < 0 ? -1 : 1;

            float ix = dx == 0 ? 1e30f : MathF.Abs(1f / dx);
            float iy = dy == 0 ? 1e30f : MathF.Abs(1f / dy);
            float iz = dz == 0 ? 1e30f : MathF.Abs(1f / dz);

            float tx = (dx < 0 ? _px - x : x + 1 - _px) * ix;
            float ty = (dy < 0 ? _py - y : y + 1 - _py) * iy;
            float tz = (dz < 0 ? _pz - z : z + 1 - _pz) * iz;

            int prevX, prevY, prevZ;
            byte hitFace;
            int axis;
            float dist;

            while (true)
            {
                prevX = x;
                prevY = y;
                prevZ = z;

                if (tx < ty && tx < tz)
                {
                    dist = tx; tx += ix; x += sx; axis = 0;
                    hitFace = sx > 0 ? FaceNegX : FacePosX;
                }
                else if (ty < tz)
                {
                    dist = ty; ty += iy; y += sy; axis = 1;
                    hitFace = sy > 0 ? FaceNegY : FacePosY;
                }
                else
                {
                    dist = tz; tz += iz; z += sz; axis = 2;
                    hitFace = sz > 0 ? FaceNegZ : FacePosZ;
                }

                if (dist > max || (y < 0 && sy < 0) || (y >= SY && sy > 0))
                    return h;

                if (!Inside(x, y, z))
                    continue;

                int idx = Index(x, y, z);
                byte b = _world[idx];
                if (b == 0) continue;

                if (hitFace == FaceNegY && dy <= 0f) continue;
                if ((_faceMask[idx] & hitFace) == 0) continue;

                h.Block = b;
                h.Face = hitFace;
                h.X = x; h.Y = y; h.Z = z;
                h.PrevX = prevX; h.PrevY = prevY; h.PrevZ = prevZ;
                h.Axis = axis;
                h.Dist = dist;
                return h;
            }
        }

        private Hit CastLayered(float dx, float dy, float dz, float max, Span<Hit> transHits, out int transCount)
        {
            transCount = 0;
            Hit opaque = default;

            int x = (int)MathF.Floor(_px);
            int y = (int)MathF.Floor(_py);
            int z = (int)MathF.Floor(_pz);

            int sx = dx < 0 ? -1 : 1;
            int sy = dy < 0 ? -1 : 1;
            int sz = dz < 0 ? -1 : 1;

            float ix = dx == 0 ? 1e30f : MathF.Abs(1f / dx);
            float iy = dy == 0 ? 1e30f : MathF.Abs(1f / dy);
            float iz = dz == 0 ? 1e30f : MathF.Abs(1f / dz);

            float tx = (dx < 0 ? _px - x : x + 1 - _px) * ix;
            float ty = (dy < 0 ? _py - y : y + 1 - _py) * iy;
            float tz = (dz < 0 ? _pz - z : z + 1 - _pz) * iz;

            int prevX, prevY, prevZ;
            byte hitFace;
            int axis;
            float dist;

            while (true)
            {
                prevX = x;
                prevY = y;
                prevZ = z;

                if (tx < ty && tx < tz)
                {
                    dist = tx; tx += ix; x += sx; axis = 0;
                    hitFace = sx > 0 ? FaceNegX : FacePosX;
                }
                else if (ty < tz)
                {
                    dist = ty; ty += iy; y += sy; axis = 1;
                    hitFace = sy > 0 ? FaceNegY : FacePosY;
                }
                else
                {
                    dist = tz; tz += iz; z += sz; axis = 2;
                    hitFace = sz > 0 ? FaceNegZ : FacePosZ;
                }

                if (dist > max || (y < 0 && sy < 0) || (y >= SY && sy > 0))
                    return opaque;

                if (!Inside(x, y, z))
                    continue;

                int idx = Index(x, y, z);
                byte b = _world[idx];
                if (b == 0) continue;

                if (hitFace == FaceNegY && dy <= 0f) continue;
                if ((_faceMask[idx] & hitFace) == 0) continue;

                Hit h = new Hit
                {
                    Block = b,
                    Face = hitFace,
                    X = x, Y = y, Z = z,
                    PrevX = prevX, PrevY = prevY, PrevZ = prevZ,
                    Axis = axis,
                    Dist = dist
                };

                if (IsTransparentBlock(b))
                {
                    if (transCount < transHits.Length)
                        transHits[transCount++] = h;
                    continue;
                }

                return h;
            }
        }

        // =========================================
        // BLOCK EDITING
        // =========================================

        private void Edit(bool place)
        {
            float cp = MathF.Cos(_pitch);

            Hit h = CastSingle(
                MathF.Sin(_yaw) * cp,
                MathF.Sin(_pitch),
                MathF.Cos(_yaw) * cp,
                6f
            );

            if (h.Block == 0) return;

            if (!place)
            {
                if (h.Y > 0)
                    SetBlockAndUpdateFaces(h.X, h.Y, h.Z, 0);
            }
            else
            {
                if (!Inside(h.PrevX, h.PrevY, h.PrevZ))
                    return;

                SetBlockAndUpdateFaces(h.PrevX, h.PrevY, h.PrevZ, _selected);

                if (Collides(_px, _feet, _pz))
                    SetBlockAndUpdateFaces(h.PrevX, h.PrevY, h.PrevZ, 0);
            }

            _dirty = true;
        }

        // =========================================
        // RENDERING
        // =========================================

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Mix(int a, int b, int t)
        {
            t = Math.Clamp(t, 0, 16);
            int inv = 16 - t;
            int r = (((a >> 16) & 255) * inv + ((b >> 16) & 255) * t) >> 4;
            int g = (((a >> 8) & 255) * inv + ((b >> 8) & 255) * t) >> 4;
            int bl = ((a & 255) * inv + (b & 255) * t) >> 4;
            return (r << 16) | (g << 8) | bl;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ShadeHit(in Hit h, float dx, float dy, float dz, int sky, bool subtleEdge)
        {
            float hx = _px + dx * h.Dist;
            float hy = _py + dy * h.Dist;
            float hz = _pz + dz * h.Dist;

            float a = h.Axis == 0 ? hz : hx;
            float b = h.Axis == 1 ? hz : hy;

            a -= MathF.Floor(a);
            b -= MathF.Floor(b);

            SampleTextureRgba(h.Block, a, b, out int texRgb, out _);

            int shade = h.Face == FaceNegY ? 0 :
                        h.Face == FacePosY ? 6 :
                        h.Axis == 0 ? 2 : 4;

            if (subtleEdge && (a < 0.025f || b < 0.025f))
                shade += 2;

            int color = Mix(texRgb, 0, shade);

            float distNorm = h.Dist * h.Dist * InvViewDistSq;
            int fog = distNorm >= 1f ? 16 : (int)(distNorm * 16f);
            return Mix(color, sky, fog);
        }

        private void Render()
        {
            float cy = MathF.Cos(_yaw);
            float sy = MathF.Sin(_yaw);
            float cp = MathF.Cos(_pitch);
            float sp = MathF.Sin(_pitch);

            const float invRW = 1f / RW;
            const float invRH = 1f / RH;
            const float aspect = (float)RW / RH;
            const int alphaMask = unchecked((int)0xFF000000);

            Span<Hit> transHits = stackalloc Hit[MaxTransHits];

            for (int j = 0; j < RH; j++)
            {
                float v = (1f - 2f * (j + 0.5f) * invRH) * 0.5f;
                float forward = cp - sp * v;
                float dy = sp + cp * v;
                int sky = _skyRow[j];
                int rowBase = j * RW;

                for (int i = 0; i < RW; i++)
                {
                    float u = (2f * (i + 0.5f) * invRW - 1f) * 0.5f * aspect;
                    float dx = sy * forward + cy * u;
                    float dz = cy * forward - sy * u;

                    Hit opaque = CastLayered(dx, dy, dz, ViewDist, transHits, out int transCount);

                    int color = opaque.Block == 0
                        ? sky
                        : ShadeHit(opaque, dx, dy, dz, sky, subtleEdge: true);

                    for (int k = transCount - 1; k >= 0; k--)
                    {
                        Hit th = transHits[k];

                        float hx = _px + dx * th.Dist;
                        float hy = _py + dy * th.Dist;
                        float hz = _pz + dz * th.Dist;

                        float a = th.Axis == 0 ? hz : hx;
                        float b = th.Axis == 1 ? hz : hy;

                        SampleTextureRgba(th.Block, a, b, out int texRgb, out byte texA);

                        // Tam transparan piksellerde arka plan (gökyüzü veya arkadaki blok) aynen kalır
                        if (texA < 128)
                            continue;

                        int shade = th.Face == FaceNegY ? 1 :
                                    th.Face == FacePosY ? 6 :
                                    th.Axis == 0 ? 3 : 4;

                        int shaded = Mix(texRgb, 0, shade);

                        float distNorm = th.Dist * th.Dist * InvViewDistSq;
                        int fog = distNorm >= 1f ? 16 : (int)(distNorm * 16f);
                        shaded = Mix(shaded, sky, fog);

                        int mixT = (texA * 16 + 127) / 255;
                        color = Mix(color, shaded, mixT);
                    }

                    _pixels[rowBase + i] = color | alphaMask;
                }
            }

            _dirty = false;
        }

        // =========================================
        // IMAGE SCALING (NEAREST-NEIGHBOR)
        // =========================================

        private void Scale()
        {
            if (_frameW != Width || _frameH != Height)
            {
                _frameW = Width;
                _frameH = Height;
                _frame = new int[Width * Height];
            }

            int lastRow = -1;

            for (int y = 0; y < _frameH; y++)
            {
                int row = y * RH / _frameH;

                if (row == lastRow)
                {
                    Array.Copy(_frame, (y - 1) * _frameW, _frame, y * _frameW, _frameW);
                    continue;
                }

                lastRow = row;
                int srcBase = row * RW;
                int dstBase = y * _frameW;

                for (int x = 0; x < _frameW; x++)
                    _frame[dstBase + x] = _pixels[srcBase + x * RW / _frameW];
            }
        }

        // =========================================
        // GUI DRAW
        // =========================================

        public override void Draw(Canvas canvas)
        {
            if (_frameW != Width || _frameH != Height)
            {
                Render();
                Scale();
            }

            canvas.DrawArray(_frame, X, Y, _frameW, _frameH);

            int mx = X + Width / 2;
            int my = Y + Height / 2;

            canvas.DrawLine(Color.White, mx - 7, my, mx + 7, my);
            canvas.DrawLine(Color.White, mx, my - 7, mx, my + 7);

            for (int b = 1; b < Palette.Length; b++)
            {
                int bx = X + 8 + (b - 1) * 28;
                int by = Y + Height - 32;

                if (b == _selected)
                    canvas.DrawFilledRectangle(Color.White, bx - 3, by - 3, 30, 30);

                canvas.DrawFilledRectangle(Color.FromArgb(Palette[b] | unchecked((int)0xFF000000)), bx, by, 24, 24);
            }

            if (!_captured)
            {
                for (int i = 0; i < 16; i++)
                    canvas.DrawLine(Color.White, mx - 8 + i, my - 40 + i / 2, mx - 8 + i, my - 24 - i / 2);
            }
        }
    }
}