# Why a successful triangulation is right

`Clipper.Triangulate` returns `Success` only after a check of the triangles it made against the paths it was given. The check never looks at the mesh the triangles were cut from. What the triangulation tells it, it checks rather than believes, and it uses integers only. This page shows that a result that passes the check is right. The check itself is code like the rest of the library: it is tested, but not formally verified. It is in [CoverCheck.cs](../src/PolyKerf/Triangulation/CoverCheck.cs).

## The claim

The paths are closed and have integer coordinates. For a point $x$ that isn't on one of their edges, let $w(x)$ be the number of times they wind around $x$, counterclockwise counted as positive. Let $s$ be $-1$ if their area, added up with signs, is negative, and $1$ if it isn't.

Call the paths valid if no two of their edges cross, that is, meet in a single point that is inside both of them, and if $w(x)$ is $0$ or $s$ at every point off their edges. This is what `Triangulate` asks for: outers all wound one way and holes the other, touching allowed, crossing not.

If the paths are valid and `Triangulate` returns `Success`, then every point that is on no edge of the paths or of the triangles lies in exactly one triangle if $w(x) = s$, and in none if $w(x) = 0$.

So the triangles don't overlap, and together with their edges they make up exactly the region inside the paths.

For paths that aren't valid, `Success` comes after the same check, or with a proof that they aren't valid. In the second case the triangles cover them as the README describes, within a few units of the edges. That part is tested, but not proven.

## What the check does

It passes in one of three ways.

1. Every triangle has a positive area, and the outlines of the triangles add up to $s$ times the outline of the paths, in the sense given below.
2. Two edges of the paths cross. The triangulation names them when it first has to lead one edge around another. The check finds both among the edges of the paths and computes the four orientations exactly.
3. The paths wind around some point a number of times other than $0$ and $s$. The triangulation names a triangle where it found this. The check computes the winding number at the middle of that triangle exactly, and the middle must not be on an edge. Paths whose points all lie on one line are left out there, as the triangulation leaves them out too. They wind around no point, so if the middle is on one of their edges, the points near it that are on none have the same winding number.

If the paths are valid, 2 and 3 can't pass, so 1 did. The rest of this page shows that 1 leads to the claim.

## Chains

A chain is a finite sum $C = \sum_i n_i [a_i, b_i]$ of directed segments, with integers $n_i$ and points $a_i \neq b_i$. For a point $x$ that is on none of its segments, let $\theta_x([a, b])$ be the angle, between $-\pi$ and $\pi$, through which the direction from $x$ turns while a point moves from $a$ to $b$. Let $\theta_x(C) = \sum_i n_i \theta_x([a_i, b_i])$.

Two facts follow from this.

- (a) $\theta_x([b, a]) = -\theta_x([a, b])$.
- (b) If $c$ is on the segment between $a$ and $b$, then $\theta_x([a, b]) = \theta_x([a, c]) + \theta_x([c, b])$. If $x$ is on the line through them, all three are $0$. If it isn't, the direction from $x$ turns steadily one way, through less than $\pi$.

The outline of a closed path $p_0, \dots, p_{k-1}$ is the chain $\sum_i [p_{i-1}, p_i]$, where $p_{-1}$ is $p_{k-1}$ and edges of length zero are left out. Going once around the path, the direction from $x$ turns by $2\pi$ times the path's winding number around $x$, and $\theta_x$ of the outline is that angle. Added up over all paths, it is $2\pi w(x)$. For a triangle with positive area, it is $2\pi$ for a point inside the triangle and $0$ for a point outside.

## The lemma

Take a chain $C$. For each line, and each segment of $C$ on that line, put $+n_i$ at $a_i$ and $-n_i$ at $b_i$. If what has been put at each point of each line adds up to zero, then $\theta_x(C) = 0$ for every point $x$ that is on none of the segments.

To prove it, take one line, choose a direction along it, and let $q_1, q_2, \dots, q_m$ be the ends of the segments on it in that order. By (b), cutting each segment at the $q_j$ that lie inside it doesn't change $\theta_x$, and by (a), each piece can be written as $\pm[q_j, q_{j+1}]$. A segment from $q_u$ to $q_v$ with $u < v$ adds $n_i$ to the coefficient of $[q_j, q_{j+1}]$ for each $j$ from $u$ to $v - 1$, and puts $+n_i$ at $q_u$ and $-n_i$ at $q_v$. A segment from $q_v$ to $q_u$ adds $-n_i$ to the same coefficients, and puts $+n_i$ at $q_v$ and $-n_i$ at $q_u$. Either way, what it adds to the coefficient of $[q_j, q_{j+1}]$ is what it puts at $q_1, \dots, q_j$ together. So the coefficient of $[q_j, q_{j+1}]$ is the sum of everything put at $q_1$ to $q_j$, which is zero. The segments on this line add nothing to $\theta_x(C)$, and since every segment lies on some line, $\theta_x(C) = 0$.

## The proof

Let $T_1, \dots, T_m$ be the triangles and $\partial T_j$ the outline of $T_j$. Let $P$ be the sum of the outlines of the paths, and $C = \sum_j \partial T_j - sP$.

The check first takes out pairs that cancel. The triangulation suggests them: the two sides of an edge between two triangles, and a side of a triangle that is all of an edge of the paths. The check takes a pair only if each of the two names the other, and if they are the same segment with opposite signs or opposite segments with the same sign. By (a), such a pair adds nothing to $\theta_x(C)$. A wrong suggestion makes the check fail, and the triangulation then runs it once more without suggestions. Everything that isn't in a pair is counted, $[a, b]$ and $[b, a]$ together by (a), and what is left goes through the test of the lemma, line by line.

So for every point $x$ that is on no edge,

$$0 = \theta_x(C) = \sum_j \theta_x(\partial T_j) - s \theta_x(P) = 2\pi \left( c(x) - s w(x) \right),$$

where $c(x)$ is the number of triangles that contain $x$. Then $c(x) = s w(x)$, which is $1$ or $0$ when the paths are valid.

None of this depends on how the triangles were made: not on the mesh, the order in which the edges went in, the swaps, or the repairs. Only the check has to be right. The tests also check the triangulations with a second check of the same kind, written separately.

## Arithmetic

Coordinates are at most $2^{61} - 1$ in size. Differences then fit in a `long`, and the product of two differences, below $2^{124}$, is computed exactly in an `Int128`. For the third check, the middle of a triangle is kept as three times its coordinates, which keeps every product below $2^{126}$. Twice the area of valid paths is below $2^{125}$. While it's being added up, the sum can go beyond the range of an `Int128`, but additions wrap around, so the final sum is still exact.

On a line, a direction is divided by the greatest common divisor of its two parts and made to point right, or up. All segments on one line then get the same direction and the same offset $d_x y - d_y x$, and a position along the line is its $x$, or its $y$ if the line is upright.

## Decimals

`Triangulate` with `PathsD` first rounds the paths to the kept decimals. The claim is about those rounded paths. The triangles' coordinates are then divided by a power of ten, which can change the last bit of a `double`.

## What isn't proven

- That `Triangulate` succeeds on every valid input. When it doesn't, it says so, with `Fail` or `PathsIntersect`, and gives no triangles, never wrong ones.
- That `NoPolygons` is right. It comes from the mesh, when no triangle is inside the paths or the points don't span an area, and the check doesn't see it.
- How near the edges the triangles stay when the paths aren't valid, after a repair or with slivers left out. The README gives the limits, and the tests check them on random input at random points.
- That the triangles are Delaunay wherever they can be. That only affects their shape.
