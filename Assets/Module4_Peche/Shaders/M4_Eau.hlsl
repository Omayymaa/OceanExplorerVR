#ifndef M4_EAU_INCLUDED
#define M4_EAU_INCLUDED

// Fonctions utilisées par le Shader Graph « M4_Eau » (noeuds Custom Function).
// Tout est calculé avec quelques sinus : pas de texture, pas de profondeur, pas de réflexion.
// Compatible Quest (Single Pass Instanced / Multiview).

// ---------- Outils ----------
float M4_Hash(float2 p)
{
    p = frac(p * float2(0.1031, 0.1030));
    p += dot(p, p.yx + 33.33);
    return frac((p.x + p.y) * p.x);
}

// Trois directions de vagues : xy = direction * fréquence, z = vitesse, w = poids
static const float4 M4_V1 = float4( 0.62,  0.31, 0.90, 0.50);
static const float4 M4_V2 = float4(-0.55,  0.95, 1.25, 0.30);
static const float4 M4_V3 = float4( 1.45, -1.05, 1.70, 0.20);

// Vagues calmes près du bateau (confort en VR), plus marquées au loin
float M4_Calme(float2 xz)
{
    return lerp(0.35, 1.0, smoothstep(3.0, 30.0, length(xz)));
}

// ---------- 1. Vagues (sommets) ----------
void M4_Vagues_float(float3 PositionWS, float Temps, float Hauteur, float Vitesse, out float3 Out)
{
    float2 p = PositionWS.xz;
    float t = Temps * Vitesse;
    float h = sin(dot(p, M4_V1.xy) + t * M4_V1.z) * M4_V1.w
            + sin(dot(p, M4_V2.xy) + t * M4_V2.z) * M4_V2.w
            + sin(dot(p, M4_V3.xy) + t * M4_V3.z) * M4_V3.w;
    Out = PositionWS + float3(0, h * Hauteur * M4_Calme(p), 0);
}

// ---------- 2. Facette : une seule normale et une seule hauteur par triangle ----------
// Facette.xy = centre du triangle (stocké dans l'UV1 du mesh) => rendu plat « low poly »
void M4_Facette_float(float4 Facette, float Temps, float Vitesse, float Relief,
                      out float3 Normale, out float Crete)
{
    float2 p = Facette.xy;
    float t = Temps * Vitesse;
    float3 a = float3(dot(p, M4_V1.xy) + t * M4_V1.z,
                      dot(p, M4_V2.xy) + t * M4_V2.z,
                      dot(p, M4_V3.xy) + t * M4_V3.z);
    float3 s, c;
    sincos(a, s, c);
    float3 poids = float3(M4_V1.w, M4_V2.w, M4_V3.w);
    c *= poids;
    float2 pente = c.x * M4_V1.xy + c.y * M4_V2.xy + c.z * M4_V3.xy;
    // petite inclinaison fixe et différente pour chaque triangle
    float r1 = M4_Hash(p), r2 = M4_Hash(p + 17.3);
    pente += (float2(r1, r2) - 0.5) * 0.7;
    Normale = normalize(float3(-pente.x * Relief, 1.0, -pente.y * Relief));
    Crete = dot(s, poids);          // -1 (creux) .. 1 (crête)
}

// ---------- 3. Couleur : bleu profond -> turquoise, plus reflet doux du ciel ----------
void M4_Couleur_float(float4 Facette, float3 Normale, float Crete, float3 Vue, float3 SoleilDir,
                      float3 Profond, float3 Turquoise, float3 Ciel,
                      float AlphaPres, out float3 Couleur, out float Alpha)
{
    float3 V = normalize(Vue);
    float peuProfond = saturate(1.0 - Facette.z + Crete * 0.16);
    float3 eau = lerp(Profond, Turquoise, peuProfond);
    // facettes tournées vers le soleil un peu plus claires
    float lum = dot(Normale, SoleilDir);
    eau *= 0.70 + 1.0 * saturate(lum);
    // Fresnel : au ras de l'eau on voit le ciel, en regardant dessous on voit le fond
    float f = 1.0 - saturate(dot(Normale, V));
    float fresnel = f * f * f;
    Couleur = lerp(eau, Ciel, fresnel * 0.42);
    Alpha = saturate(lerp(AlphaPres, 1.0, smoothstep(0.25, 0.75, f)));
}

// ---------- 4. Écume : crêtes et coque du bateau ----------
void M4_Ecume_float(float3 PositionWS, float Hauteur, float Temps,
                    float SeuilCrete, float LargeurCoque, out float Ecume)
{
    float2 p = PositionWS.xz;

    // a) crêtes : petites touches d'écume anguleuses, seulement en haut des vagues
    float r0 = length(p);
    float haut = PositionWS.y / max(Hauteur * M4_Calme(p), 0.001);   // -1 (creux) .. 1 (crête)
    float t = Temps * 0.25;
    float2 q = float2(p.x * 0.42 + p.y * 0.16 + t, p.y * 1.10 - p.x * 0.30);
    float2 tri = abs(frac(q) - 0.5) * 2.0;                           // motif triangulaire
    float2 tri2 = abs(frac(q.yx * 2.3 + 0.37) - 0.5) * 2.0;
    float motif = tri.x * 0.4 + tri.y * 0.3 + tri2.x * 0.3;          // 0..1
    float crete = smoothstep(SeuilCrete, SeuilCrete + 0.04, haut * 0.6 + motif * 0.55 - 0.2);
    crete *= smoothstep(4.0, 9.0, r0) * (1.0 - smoothstep(45.0, 110.0, r0)) * 0.7;

    // b) coque : distance à la silhouette du bateau (demi-largeur 1.1 m, pointe à z = 3.4)
    float av = saturate((p.y - 0.9) / 2.5);
    float demi = 1.10 * (1.0 - av * av);
    float d = max(abs(p.x) - demi, -(p.y + 2.35));
    d = max(d, (p.y - 3.4) * 0.8);
    float onde = sin(p.x * 5.1 + p.y * 3.7 + Temps * 1.3) * 0.5
               + sin(p.y * 7.3 - p.x * 2.9 - Temps * 0.9) * 0.5;
    float bord = LargeurCoque * (1.0 + 0.45 * onde);
    float coque = 1.0 - smoothstep(bord * 0.75, bord, d);
    // deuxième anneau fin qui s'éloigne doucement
    float phase = frac(Temps * 0.12);
    float r = LargeurCoque * (1.3 + phase * 3.0);
    float anneau = (1.0 - smoothstep(0.03, 0.07, abs(d - r - onde * 0.06))) * (1.0 - phase) * 0.55;

    Ecume = saturate(max(crete, max(coque, anneau)));
}

// ---------- 5. Soleil : chemin doré + petits éclats en losange ----------
void M4_Soleil_float(float3 PositionWS, float4 Facette, float3 Normale, float3 Vue, float3 SoleilDir,
                     float Temps, float Eclats, out float Reflet)
{
    float3 V = normalize(Vue);
    float3 R = reflect(-V, Normale);
    float s = saturate(dot(R, SoleilDir));
    float s4 = s * s; s4 *= s4;
    float s16 = s4 * s4; s16 *= s16;
    float chemin = s16 * 0.16 + s16 * s16 * 0.55;

    // éclats : une grille de petits losanges qui s'allument et s'éteignent
    float2 g = PositionWS.xz * 3.0;
    float2 id = floor(g);
    float2 q = abs(frac(g) - 0.5);
    float h = M4_Hash(id);
    float allume = saturate(sin(Temps * (1.0 + h * 2.0) + h * 40.0) * 5.0 - 4.1);
    float dist = length(PositionWS.xz);
    float losange = step(q.x * 1.6 + q.y, 0.26 * allume) * (1.0 - smoothstep(18.0, 40.0, dist));
    // les éclats n'apparaissent que du côté du soleil
    float3 H = normalize(V + SoleilDir);
    float zone = smoothstep(0.80, 0.97, H.y);

    Reflet = chemin + losange * zone * Eclats;
}
#endif
