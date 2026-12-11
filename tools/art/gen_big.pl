# Writes units_9_generated.txt: the 3x3 Apocalypse and Nuke, drawn from shapes rather than by hand.
# Run: perl gen_big.pl
use strict; use warnings;
my $out = "# Made by gen_big.pl, edit that script instead of this file\n";

# Apocalypse: a cross of four cannons around a glowing core, only on its five cells
my @arm = (   # one cannon pointing up, 16x16
"................",
"......nmmM......",
"......nmmM......",
".....nnmmMM.....",
".....nmrrmM.....",
".....nmmmmM.....",
"......nmmM......",
"......nmmM......",
".....nmmmmM.....",
"....nmmmmmmM....",
"....nmmMMmmM....",
"...nmmmmmmmmM...",
"...nmmmmmmmmM...",
"..nmmmmmmmmmmM..",
"..nmmmmmmmmmmM..",
"..MMMMMMMMMMMM..");
my @core = (
"..MMMMMMMMMMMM..",
".MmmmmmmmmmmmmM.",
"MmmmMMMMMMMMmmmM",
"MmmMrrrrrrrrMmmM",
"MmMrrooooooorMmM",
"MmMroooaaaoorMmM",
"MmMrooaaaaaorMmM",
"MmMrooaawaaorMmM",
"MmMrooaaaaaorMmM",
"MmMroooaaaoorMmM",
"MmMrroooooorrMmM",
"MmmMrrrrrrrrMmmM",
"MmmmMMMMMMMMmmmM",
".MmmmmmmmmmmmmM.",
"..MMMMMMMMMMMM..",
"................");
sub rot { my @g = @_; my @r; for my $x (0..15) { $r[$x] = join '', map { substr($g[15 - $_], $x, 1) } 0..15 } @r }  # clockwise
my @right = rot(@arm); my @down = rot(@right); my @left = rot(@down);
my @blank = ('.' x 16) x 16;
my @cells = ([\@blank, \@arm, \@blank], [\@left, \@core, \@right], [\@blank, \@down, \@blank]);
$out .= "= apocalypse units 3 3\n";
for my $cy (0..2) { for my $y (0..15) { my $row = join '', map { $cells[$cy][$_]->[$y] } 0..2; $row =~ s/\.+$//; $out .= ($row eq '' ? '.' : $row) . "\n" } }

# Nuke: a round bomb with fins and a radiation sign, filling its 3x3 cells
$out .= "\n= nuke units 3 3\n\@ g=6b7a3a G=4a5626 h=8fa052 Y=f5d142 K=1c1c14\n";
my ($cx, $cy, $r) = (23.5, 25.5, 17.5);
for my $y (0..47) {
  my $row = '';
  for my $x (0..47) {
    my ($dx, $dy) = ($x - $cx, $y - $cy); my $d = sqrt($dx * $dx + $dy * $dy);
    my $ch = '.';
    # tail fins above the bomb
    if ($y >= 2 && $y <= 9 && (abs($x - 15.5) <= 2.5 || abs($x - 31.5) <= 2.5 || abs($x - 23.5) <= 1.5)) { $ch = $y <= 3 ? 'M' : 'm' }
    if ($y >= 8 && $y <= 9 && abs($x - 23.5) <= 9.5) { $ch = 'M' }
    if ($d <= $r) {
      my $light = -($dx + $dy) / $r;
      $ch = $light > 0.75 ? 'h' : $light < -0.55 ? 'G' : 'g';
      if (abs($y - 13.5) < 1) { $ch = 'G' }
      # radiation sign: yellow disc, three dark blades and a dark centre
      if ($d <= 9.5) {
        $ch = 'Y';
        my $a = atan2($dy, $dx) * 180 / 3.14159265 + 90; $a += 360 while $a < 0; $a = $a % 120;
        $ch = 'K' if $d >= 2.8 && $d <= 8.5 && $a < 60;
        $ch = 'K' if $d < 1.8;
      }
    }
    $row .= $ch;
  }
  $row =~ s/\.+$//; $out .= ($row eq '' ? '.' : $row) . "\n";
}
open my $f, '>', 'units_9_generated.txt' or die; print $f $out; close $f;
