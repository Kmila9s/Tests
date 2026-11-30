-- `y <= a <= b` assigns the comparison a <= b to y; `v := a <= b` too (the first top-level
-- `<=`/`:=` is the assignment). Before v3.2.4 I the constructor split `v := a <= b` at `<=`.
entity cmp_assign is
end entity;

architecture sim of cmp_assign is
  signal a, b : integer := 0;
  signal y, z : boolean := false;
begin
  y <= a <= b;
  process (a, b)
    variable v : boolean;
  begin
    v := a <= b;
    z <= v;
  end process;
  stim : process
  begin
    a <= 1; b <= 2; wait for 1 ns;
    a <= 3; wait for 1 ns;
    b <= 3; wait for 1 ns;
    wait;
  end process;
end architecture;
