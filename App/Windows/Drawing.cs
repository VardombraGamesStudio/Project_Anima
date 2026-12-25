using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace AnimaTools
{
    /// <summary>
    /// The light work behind the card slot test. It draws a small picture that nobody sees, over and over, on one NVIDIA card, so the
    /// card wakes up. It only uses DirectX 11, which is part of Windows. One picture is 512 x 512, so it takes about 1 MB of
    /// the card's memory. Every round is sized to take a few hundredths of a second, so the screen stays smooth.
    /// </summary>
    sealed unsafe class Drawing : CardWork
    {
        // What the card draws: one triangle that covers the picture, and some math for every dot.
        const string Shader = @"
cbuffer Work { uint steps; uint3 unused; };
float4 Corner(uint id : SV_VertexID) : SV_Position { return float4(id == 2 ? 3 : -1, id == 1 ? 3 : -1, 0, 1); }
float4 Dot(float4 at : SV_Position) : SV_Target
{
    float2 here = at.xy / 256 - 1, p = here;
    for (uint i = 0; i < steps; i++) p = frac(float2(p.x * p.x - p.y * p.y, 2 * p.x * p.y) + here);
    return float4(p, 0, 1);
}";
        const int Size = 512, Draws = 8, Nvidia = 0x10DE;

        readonly Thread worker;
        volatile bool stop;

        /// <summary>Bus says which card: the place it's plugged in. With -1 it takes the only NVIDIA card there is.</summary>
        public Drawing(int bus)
        {
            worker = new Thread(() =>
            {
                try { Work(bus); }
                catch (DllNotFoundException) { Trouble = "a part of DirectX is missing"; }
                catch (EntryPointNotFoundException) { Trouble = "a part of DirectX is missing"; }
                catch (Failed problem) { Trouble = problem.Message; }
                catch (Exception problem) { Trouble = "it couldn't draw (" + problem.GetType().Name + ")"; }   // nothing in here may close the app
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            worker.Start();
        }

        public override void Dispose() { stop = true; worker.Join(6000); }

        class Failed : Exception { public Failed(string what) : base(what) { } }

        static void Ok(int answer, string step) { if (answer < 0) throw new Failed(step + " didn't work (0x" + answer.ToString("X8") + ")"); }

        /// <summary>DirectX hands out things with a numbered list of what they can do. This is entry n of that list.</summary>
        static void* Do(IntPtr thing, int n) { return (*(void***)thing)[n]; }
        static void Free(IntPtr thing) { if (thing != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Do(thing, 2))(thing); }

        void Work(int bus)
        {
            IntPtr card = Find(bus), device = IntPtr.Zero, to = IntPtr.Zero, picture = IntPtr.Zero, target = IntPtr.Zero, corner = IntPtr.Zero, dot = IntPtr.Zero, facts = IntPtr.Zero, one = IntPtr.Zero, two = IntPtr.Zero;
            try
            {
                int level;
                Ok(D3D11CreateDevice(card, 0, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, out device, out level, out to), "Starting DirectX 11 on the card");
                var shape = stackalloc int[11] { Size, Size, 1, 1, 28, 1, 0, 0, 0x20, 0, 0 };   // normal colors, and the card can draw on it
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr, IntPtr*, int>)Do(device, 5))(device, shape, IntPtr.Zero, &picture), "Making the picture");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Do(device, 9))(device, picture, IntPtr.Zero, &target), "Making the picture");
                var small = stackalloc int[6] { 16, 0, 4, 0, 0, 0 };   // 16 bytes the shader can read
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr, IntPtr*, int>)Do(device, 3))(device, small, IntPtr.Zero, &facts), "Preparing the drawing");
                Compile(device, "Corner", "vs_4_0", 12, out corner);
                Compile(device, "Dot", "ps_4_0", 15, out dot);
                var question = stackalloc int[2] { 0, 0 };   // "is the card done with everything before this?"
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Do(device, 24))(device, question, &one), "Preparing the drawing");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Do(device, 24))(device, question, &two), "Preparing the drawing");

                var place = stackalloc float[6] { 0, 0, Size, Size, 0, 1 };
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, float*, void>)Do(to, 44))(to, 1, place);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, void>)Do(to, 24))(to, 4);   // triangles
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Do(to, 11))(to, corner, IntPtr.Zero, 0);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Do(to, 9))(to, dot, IntPtr.Zero, 0);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Do(to, 16))(to, 0, 1, &facts);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Do(to, 33))(to, 1, &target, IntPtr.Zero);

                var work = stackalloc uint[4] { 32, 0, 0, 0 };
                // One round is always waiting behind the one it's drawing. With breaks in between, a resting card goes back to sleep.
                IntPtr now = one, next = two;
                Give(to, facts, work, now);
                var clock = Stopwatch.StartNew();
                while (!stop)
                {
                    Give(to, facts, work, next);
                    while (!Ready(to, now))
                    {
                        if (clock.ElapsedMilliseconds > 4000) throw new Failed("The card took too long to draw");
                        Thread.Sleep(1);
                    }
                    Pictures++;
                    // More math on a fast card, less on a slow one.
                    if (clock.ElapsedMilliseconds < 25 && work[0] < 65536) work[0] *= 2;
                    else if (clock.ElapsedMilliseconds > 80 && work[0] > 16) work[0] /= 2;
                    clock.Restart();
                    var last = now; now = next; next = last;
                }
            }
            finally { foreach (var thing in new[] { two, one, facts, dot, corner, target, picture, to, device, card }) Free(thing); }
        }

        /// <summary>Sends one round of drawing off to the card, with a mark behind it.</summary>
        static void Give(IntPtr to, IntPtr facts, uint* work, IntPtr mark)
        {
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, uint*, uint, uint, void>)Do(to, 48))(to, facts, 0, IntPtr.Zero, work, 0, 0);
            for (var i = 0; i < Draws; i++) ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)Do(to, 13))(to, 3, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Do(to, 28))(to, mark);
            Ready(to, mark);   // asking also sends it off
        }

        /// <summary>Is the card done with everything before this mark?</summary>
        static bool Ready(IntPtr to, IntPtr mark)
        {
            int yes = 0, answer = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, uint, uint, int>)Do(to, 29))(to, mark, &yes, 4, 0);
            Ok(answer, "Drawing");
            return answer == 0;
        }

        /// <summary>The card in this place. Never another one: if it isn't sure, it doesn't draw.</summary>
        static IntPtr Find(int bus)
        {
            IntPtr list = IntPtr.Zero, found = IntPtr.Zero;
            var id = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            Ok(CreateDXGIFactory1(ref id, out list), "Asking DirectX for the cards");
            try
            {
                var facts = stackalloc byte[304];   // Windows calls this block DXGI_ADAPTER_DESC
                for (uint i = 0; i < 32; i++)
                {
                    IntPtr card;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Do(list, 12))(list, i, &card) < 0) break;
                    var right = ((delegate* unmanaged[Stdcall]<IntPtr, byte*, int>)Do(card, 8))(card, facts) >= 0
                        && *(int*)(facts + 256) == Nvidia && (bus < 0 || RealWindows.BusOf(*(long*)(facts + 296)) == bus);
                    if (!right) { Free(card); continue; }
                    if (found != IntPtr.Zero) { Free(card); Free(found); throw new Failed("There's more than one card it could be"); }
                    found = card;
                }
            }
            finally { Free(list); }
            if (found == IntPtr.Zero) throw new Failed("DirectX didn't find that NVIDIA card");
            return found;
        }

        static void Compile(IntPtr device, string name, string kind, int maker, out IntPtr shader)
        {
            var text = Encoding.ASCII.GetBytes(Shader);
            IntPtr code, words, made = IntPtr.Zero;
            Ok(D3DCompile(text, (IntPtr)text.Length, null, IntPtr.Zero, IntPtr.Zero, name, kind, 0, 0, out code, out words), "Preparing the drawing");
            try
            {
                var bytes = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Do(code, 3))(code);
                var size = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Do(code, 4))(code);
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Do(device, maker))(device, bytes, size, IntPtr.Zero, &made), "Preparing the drawing");
            }
            finally { Free(code); Free(words); }
            shader = made;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int kind, IntPtr software, uint flags, IntPtr levels, uint count, uint version, out IntPtr device, out int level, out IntPtr context);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi, BestFitMapping = false)]
        static extern int D3DCompile(byte[] text, IntPtr size, string file, IntPtr defines, IntPtr include, string entry, string kind, uint flags, uint more, out IntPtr code, out IntPtr words);
    }
}
