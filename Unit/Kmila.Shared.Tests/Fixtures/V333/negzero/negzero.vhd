entity negzero is end entity;
architecture a of negzero is
  signal r, s, t : real := 1.0;
begin
  process
    variable x : real := 0.0;
  begin
    wait for 1 ns;
    r <= -0.0;
    s <= -x;
    t <= -(-x);
    wait for 1 ns;
    report "r=" & real'image(r) & " s=" & real'image(s) & " t=" & real'image(t);
    wait;
  end process;
end architecture;
