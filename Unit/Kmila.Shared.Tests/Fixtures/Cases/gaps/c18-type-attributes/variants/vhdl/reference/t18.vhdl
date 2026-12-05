entity t18 is end;
architecture a of t18 is
  type st is (idle, run, stop);
  signal s : st := run;
  signal b : bit := '1';
  signal n1, n2, n3, n4, n5, n6 : integer := 0;
  signal f1, f2 : boolean := false;
begin
  n1 <= st'pos(stop);
  n2 <= bit'pos(b);
  n3 <= boolean'pos(true);
  n4 <= character'pos('A');
  n5 <= integer'high;
  n6 <= st'pos(s);
  f1 <= st'val(1) = run;
  f2 <= st'high = stop;
end;
