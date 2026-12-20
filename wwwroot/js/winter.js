// Yangi yil kayfiyati: yengil qor va gulchambar. Bosishlarga xalaqit bermaydi (pointer-events: none).
(function () {
    function start() {
        var test = !!document.getElementById("questionBox");
        var front = !test && !!document.querySelector(".lg-body, .hero");
        document.documentElement.classList.toggle("wn-test", test);

        var garland = document.createElement("div");
        garland.className = "wn-garland";
        garland.setAttribute("aria-hidden", "true");
        var colors = ["#ff5a63", "#ffd166", "#4fd18b", "#7fd8ff"];
        var bulbs = Math.min(44, Math.floor(window.innerWidth / 32));
        for (var i = 0; i < bulbs; i++) {
            var b = document.createElement("i");
            b.style.setProperty("--c", colors[i % colors.length]);
            b.style.setProperty("--d", (i % 4) * 0.6 + "s");
            garland.appendChild(b);
        }
        document.body.appendChild(garland);

        if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;

        var canvas = document.createElement("canvas");
        canvas.className = "wn-snow" + (front ? " wn-front" : "");
        canvas.setAttribute("aria-hidden", "true");
        document.body.appendChild(canvas);
        var ctx = canvas.getContext("2d");
        var w, h, flakes = [];

        function resize() {
            w = canvas.width = window.innerWidth;
            h = canvas.height = window.innerHeight;
            // Telefonda va test paytida qor kamroq
            var n = Math.min(test ? 30 : 70, Math.round(w / (test ? 40 : 18)));
            while (flakes.length < n) flakes.push({ x: Math.random() * w, y: Math.random() * h, r: 1 + Math.random() * 2.2, v: 14 + Math.random() * 30, p: Math.random() * 6.3 });
            flakes.length = n;
        }
        resize();
        window.addEventListener("resize", resize);

        var last = 0;
        function frame(t) {
            requestAnimationFrame(frame);
            if (t - last < 33) return; // ~30 kadr/s — batareyani tejaydi
            var dt = Math.min((t - last) / 1000, 0.1);
            last = t;
            ctx.clearRect(0, 0, w, h);
            ctx.fillStyle = "rgba(235, 248, 255, .75)";
            ctx.beginPath();
            for (var i = 0; i < flakes.length; i++) {
                var f = flakes[i];
                f.y += f.v * dt;
                f.x += Math.sin(t / 1400 + f.p) * 12 * dt;
                if (f.y > h + 4) { f.y = -4; f.x = Math.random() * w; }
                ctx.moveTo(f.x + f.r, f.y);
                ctx.arc(f.x, f.y, f.r, 0, 6.2832);
            }
            ctx.fill();
        }
        requestAnimationFrame(frame); // yashirin tabda brauzer o'zi to'xtatadi
    }
    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", start);
    else start();
})();
