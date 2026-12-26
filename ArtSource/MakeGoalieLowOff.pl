#!/usr/bin/perl
# Builds Assets/Art/Resources/Art/GoalieLowOff.json: the low save on the off-stick side.
# It starts from the approved HipOff clip in HighHip.json (same timing, contact on frame 24 of 65, 50 Hz) and takes it down:
# the hips sink, the chest turns and folds over the ball, the lead foot steps out and the trail knee drops to the grass.
# Run from the project folder: perl ArtSource/MakeGoalieLowOff.pl
use strict; use warnings; use constant PI => 4*atan2(1,1);
my $H = 2.12; my $N = 10; my $contact = 24;
my @bind = map { [ map { $_/$H } @$_ ] } ([0,.709,-.007],[0,.886,-.009],[0,1.720,0],[0,1.80,.02],
  [-.138,.722,.019],[-.175,.470,.161],[-.215,.204,.032],[.138,.722,.019],[.175,.470,.161],[.215,.204,.032]);
# ---- the pose at contact (positions are offsets from the bind pose in body heights; +x = toward the ball)
my %deep = ( pelvis => [.175,-.165,.05], pelvisRot => e(12,22,-4), spine => e(30,38,-20), head => e(24,32,-8),
             trail => [-.045,.050,-.015], trailRot => e(38,-6,0), lead => [.275,0,.095], leadRot => e(0,24,0) );

sub e { my($x,$y,$z)=map{$_*PI/360}@_; return qm(qm([0,sin $y,0,cos $y],[sin $x,0,0,cos $x]),[0,0,sin $z,cos $z]); } # Unity order
sub qm { my($a,$b)=@_; my($x,$y,$z,$w)=@$a; my($X,$Y,$Z,$W)=@$b; [$w*$X+$x*$W+$y*$Z-$z*$Y,$w*$Y-$x*$Z+$y*$W+$z*$X,$w*$Z+$x*$Y-$y*$X+$z*$W,$w*$W-$x*$X-$y*$Y-$z*$Z] }
sub qv { my($q,$v)=@_; my $r=qm(qm($q,[@$v,0]),[-$q->[0],-$q->[1],-$q->[2],$q->[3]]); [@$r[0..2]] }
sub nq { my $q=shift; my $l=sqrt(dot4($q,$q)); [map{$_/$l}@$q] } sub dot4 { my($a,$b)=@_; my $s=0; $s+=$a->[$_]*$b->[$_] for 0..3; $s }
sub sl { my($a,$b,$t)=@_; $b=[map{-$_}@$b] if dot4($a,$b)<0; nq([map{$a->[$_]*(1-$t)+$b->[$_]*$t}0..3]) }
sub add{[map{$_[0][$_]+$_[1][$_]}0..2]} sub sub3{[map{$_[0][$_]-$_[1][$_]}0..2]} sub mul{my($a,$k)=@_;[map{$_*$k}@$a]}
sub dot{my($a,$b)=@_;$a->[0]*$b->[0]+$a->[1]*$b->[1]+$a->[2]*$b->[2]} sub len{sqrt dot($_[0],$_[0])} sub unit{mul($_[0],1/len($_[0]))}
sub mix{my($a,$b,$t)=@_;[map{$a->[$_]*(1-$t)+$b->[$_]*$t}0..2]}
sub swing{my($a,$b)=(unit($_[0]),unit($_[1]));nq([$a->[1]*$b->[2]-$a->[2]*$b->[1],$a->[2]*$b->[0]-$a->[0]*$b->[2],$a->[0]*$b->[1]-$a->[1]*$b->[0],1+dot($a,$b)])}
sub ss{my $x=shift;$x=0 if $x<0;$x=1 if $x>1;$x*$x*(3-2*$x)}

open my $f,'<','Assets/Art/Resources/Art/HighHip.json' or die $!; my $j=do{local $/;<$f>}; my @c;
push @c,[split /,/,$1] while $j=~/"values":\[([^\]]*)\]/g; my @v=@{$c[3]}; my $frames=@v/($N*7);
my @out;
for my $k (0..$frames-1) {
  my(@p,@q); for my $i (0..$N-1){ my $o=($k*$N+$i)*7; push @p,add($bind[$i],[@v[$o..$o+2]]); push @q,nq([@v[$o+3..$o+6]]); }
  my @o=map{[@$_]}@p; my @r=map{[@$_]}@q;
  my $w=$k<=$contact ? ss($k/$contact) : 1-ss(($k-$contact-6)/26);
  $p[0]=mix($o[0],add($bind[0],$deep{pelvis}),$w); $q[0]=sl($r[0],$deep{pelvisRot},$w);
  $q[1]=$q[2]=sl($r[1],$deep{spine},$w); $q[3]=sl($r[3],$deep{head},$w);
  $p[1]=add($p[0],qv($q[0],sub3($bind[1],$bind[0]))); $p[2]=add($p[1],qv($q[1],sub3($bind[2],$bind[1]))); $p[3]=add($p[2],qv($q[2],sub3($bind[3],$bind[2])));
  for my $leg ([4,'trail',[-.1,-.6,1]],[7,'lead',[.45,.35,1]]) {
    my($t,$name,$pole)=@$leg; my($s,$a)=($t+1,$t+2);
    $p[$t]=add($p[0],qv($q[0],sub3($bind[$t],$bind[0])));
    $p[$a]=mix($o[$a],add($bind[$a],$deep{$name}),$w); $q[$a]=sl($r[$a],$deep{$name.'Rot'},$w);
    my $l1=len(sub3($bind[$s],$bind[$t])); my $l2=len(sub3($bind[$a],$bind[$s]));
    my $d=sub3($p[$a],$p[$t]); my $L=len($d); my $most=($l1+$l2)*.995;
    if($L>$most){ $p[$a]=add($p[$t],mul($d,$most/$L)); $d=sub3($p[$a],$p[$t]); $L=$most; }
    my $n=unit($d); my $cos=($l1*$l1+$L*$L-$l2*$l2)/(2*$l1*$L); $cos=1 if $cos>1; $cos=-1 if $cos<-1;
    my $was=sub3($o[$s],$o[$t]); my $way=mix(unit($was),unit($pole),$w); my $perp=unit(sub3($way,mul($n,dot($way,$n))));
    $p[$s]=add($p[$t],add(mul($n,$l1*$cos),mul($perp,$l1*sqrt(1-$cos*$cos))));
    $q[$t]=qm(swing($was,sub3($p[$s],$p[$t])),$r[$t]); $q[$s]=qm(swing(sub3($o[$a],$o[$s]),sub3($p[$a],$p[$s])),$r[$s]);
  }
  for my $i (0..$N-1){ my $d=sub3($p[$i],$bind[$i]); push @out,map{my $s=sprintf '%.5f',$_; $s=~s/0+$//; $s=~s/\.$/.0/; $s=~s/^-0\.0$/0.0/; $s}@$d,@{$q[$i]}; }
  printf "f%d hip %.2f kneeL %.2f kneeR %.2f neck (%.2f %.2f %.2f) footL %.2f\n",$k,$p[4][1]*$H,$p[5][1]*$H,$p[8][1]*$H,(map{$_*$H}@{$p[2]}),$p[6][1]*$H if $k%8==0;
}
open my $g,'>','Assets/Art/Resources/Art/GoalieLowOff.json' or die $!;
print $g '{"version":1,"bones":["Pelvis","Spine","Neck","Head","Thigh_L","Shin_L","Foot_L","Thigh_R","Shin_R","Foot_R"],"clips":[{"contact":',$contact,',"values":[',join(',',@out),"]}]}\n";
