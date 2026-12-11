# Writes terrain_generated.txt: the terrain tiles, built from patterns so they tile cleanly.
# Run: perl gen_terrain.pl
use strict; use warnings;
my $out = "# Made by gen_terrain.pl, edit that script instead of this file\n";
my $seed = 1;
sub rnd { $seed = ($seed * 1103515245 + 12345) % 2147483648; $seed / 2147483648 }
sub blank { my $c = shift; [map { [($c) x 16] } 0..15] }
sub emit { my ($name, $g, $pal) = @_; $out .= "\n= $name terrains 1 1 flat\n\@ $pal\n"; $out .= join('', @$_) . "\n" for @$g }
sub dots { my ($g, $ch, $n) = @_; for (1..$n) { $g->[int(rnd() * 16)][int(rnd() * 16)] = $ch } }
sub blades { my ($g, $n) = @_; for (1..$n) { my ($x, $y) = (int(rnd() * 16), int(rnd() * 15)); $g->[$y][$x] = 'l'; $g->[($y + 1) % 16][$x] = 'd' } }
sub waves { my ($g, $n) = @_; for (1..$n) { my ($x, $y) = (int(rnd() * 16), int(rnd() * 16)); $g->[$y][$x % 16] = 'l'; $g->[$y][($x + 1) % 16] = 'l'; $g->[($y + 1) % 16][($x + 2) % 16] = 'l'; $g->[($y + 1) % 16][($x + 3) % 16] = 'l'; $g->[$y][($x + 4) % 16] = 'd' } }
sub tiles { my ($g, $size) = @_; for my $y (0..15) { for my $x (0..15) { my ($tx, $ty) = ($x % $size, $y % $size);
  $g->[$y][$x] = ($tx == $size - 1 || $ty == $size - 1) ? 'd' : ($tx == 0 || $ty == 0) ? 'l' : $g->[$y][$x] } } }

$seed = 11; my $g = blank('b'); dots($g, 'd', 14); blades($g, 12); emit('grass', $g, 'b=5f9a3e d=4a7f2e l=7cbf55');
$seed = 12; $g = blank('b'); dots($g, 'd', 14); blades($g, 12); dots($g, 'r', 2); emit('dark_grass', $g, 'b=2f4f24 d=223a1a l=4a6b33 r=6a2030');
$seed = 13; $g = blank('b'); for (1..7) { my ($x, $y) = (int(rnd() * 16), int(rnd() * 16)); $g->[$y][$x] = 'd'; $g->[$y][($x + 1) % 16] = 'd'; $g->[($y + 1) % 16][$x] = 'd'; $g->[($y + 15) % 16][($x + 1) % 16] = 'l' } emit('mud', $g, 'b=6b4a2e d=553a22 l=86603c');
$seed = 14; $g = blank('b'); waves($g, 6); emit('water', $g, 'b=3f6fd0 d=2a4a94 l=7aa2f0');
$seed = 15; $g = blank('b'); waves($g, 6); dots($g, 'y', 3); emit('holy_water', $g, 'b=7ec8e0 d=5aa8c8 l=d8f4ff y=f5d142');
$seed = 16; $g = blank('b'); waves($g, 5); for (1..4) { my ($x, $y) = (int(rnd() * 15), int(rnd() * 15)); $g->[$y][$x] = 'o'; $g->[$y][$x + 1] = 'o'; $g->[$y + 1][$x] = 'o'; $g->[$y + 1][$x + 1] = 'o' } emit('poisoned_water', $g, 'b=5ab83a d=3a8a2a l=a8f070 o=c8ff90');
$seed = 17; $g = blank('b'); waves($g, 5); dots($g, 'p', 3); emit('oil', $g, 'b=1e1e24 d=121216 l=4a4a5a p=6a4a8a');
$seed = 18; $g = blank('b'); waves($g, 6); emit('blood', $g, 'b=a01a1a d=7a1010 l=d84040');
$seed = 19; $g = blank('b'); for (1..10) { my ($x, $y) = (int(rnd() * 16), int(rnd() * 16)); for my $d ([0,0],[1,0],[2,0],[1,-1],[3,0]) { $g->[($y + $d->[1]) % 16][($x + $d->[0]) % 16] = 'l' } } dots($g, 'd', 8); emit('fog', $g, 'b=c8ccd4 d=aab0bc l=eef0f4');
$g = blank('b'); tiles($g, 8); emit('gray_floor_tiles', $g, 'b=6a6a74 d=3e3e46 l=85858f');
$g = blank('b'); tiles($g, 8); emit('lower_gray_floor_tiles', $g, 'b=3e3e46 d=26262c l=4e4e58');
$g = blank('b'); tiles($g, 8); emit('white_floor_tiles', $g, 'b=d8d2d0 d=a8a0a0 l=f0ecea');
# Cobbles: rows of stones of different widths with dark gaps
$g = blank('b'); my @cuts = ([0, 5, 11], [3, 8, 13], [1, 6, 10], [4, 9, 14]);
for my $y (0..15) { my $band = int($y / 4); for my $x (0..15) { my $edge = ($y % 4 == 3) || grep { $_ == $x } @{$cuts[$band]}; $g->[$y][$x] = $edge ? 'd' : ($y % 4 == 0) ? 'l' : 'b' } }
emit('stone_floor', $g, 'b=7a7a80 d=4a4a50 l=96969c');
# Hole: grey floor with a dark ragged hole
$g = blank('b'); tiles($g, 8);
for my $y (0..15) { for my $x (0..15) { my $d = sqrt(($x - 7.5) ** 2 + ($y - 7.5) ** 2) + (($x * 7 + $y * 3) % 5) * 0.3; $g->[$y][$x] = 'k' if $d < 6; $g->[$y][$x] = 'e' if $d >= 6 && $d < 6.8 } }
emit('hole_in_floor', $g, 'b=6a6a74 d=3e3e46 l=85858f k=0c0a10 e=24222a');
# Consecrated ground: pale stone with a gold ring and cross
$g = blank('b'); tiles($g, 16);
for my $y (0..15) { for my $x (0..15) { my $d = sqrt(($x - 7.5) ** 2 + ($y - 7.5) ** 2); $g->[$y][$x] = 'y' if $d > 4.6 && $d < 5.8; $g->[$y][$x] = 'y' if ($x == 7 || $x == 8) && $y >= 4 && $y <= 11; $g->[$y][$x] = 'y' if ($y == 6 || $y == 7) && $x >= 5 && $x <= 10 } }
emit('consecrated_ground', $g, 'b=f0ecdc d=d0c8b0 l=fffcf0 y=e0b030');
# High ground: a raised plateau, light top and a cliff face at the bottom
$g = blank('b'); $seed = 21; blades($g, 6);
for my $x (0..15) { $g->[0][$x] = 'l'; $g->[1][$x] = 'l' if $x % 3; $g->[13][$x] = 'c'; $g->[14][$x] = 'c'; $g->[15][$x] = 'C'; $g->[12][$x] = 'd' }
emit('high_ground', $g, 'b=a8b060 d=8a9048 l=c8d080 c=8a6a40 C=5e4a2e');
# Mountains: a peak filling the tile on a ground colour
for my $m (['mountain', 'b=7a6044 d=5e4a33 l=9a8060 g=6b5a42 w=f0f0f4 s=c8c8d0'], ['green_mountain', 'b=4f8a3a d=356b28 l=6faa50 g=5f9a3e w=f0f0f4 s=c8c8d0']) {
  $g = blank('g');
  for my $y (0..15) { for my $x (0..15) {
    my $half = ($y - 1) * 0.55; my $cx = 7.5;
    next if $y < 1 || abs($x - $cx) > $half;
    $g->[$y][$x] = $x < $cx ? 'l' : 'd';
    $g->[$y][$x] = 'b' if abs($x - $cx) < $half * 0.35;
    $g->[$y][$x] = ($x < $cx ? 'w' : 's') if $y <= 5;
  } }
  emit($m->[0], $g, $m->[1]);
}
open my $f, '>', 'terrain_generated.txt' or die; print $f $out; close $f;
