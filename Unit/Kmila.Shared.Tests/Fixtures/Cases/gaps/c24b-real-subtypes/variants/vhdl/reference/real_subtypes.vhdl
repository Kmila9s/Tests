-- Subtypes of real in objects and record fields (C24b).
entity real_subtypes is
end entity;
architecture sim of real_subtypes is
  subtype pv is real range -3.5 to 3.5;
  type polar is record
    mag : real;
    arg : pv;
  end record;
  signal a, b, c : real := 0.0;
  signal s : pv := 1.25;
begin
  process
    variable p : polar := (2.0, 0.75);
    variable v : pv := -0.5;
  begin
    wait for 1 ns;
    a <= p.arg;
    p.arg := 1.5;
    b <= p.arg + v;
    c <= s * 2.0;
    wait;
  end process;
end architecture;
