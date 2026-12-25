entity timefn is end entity;
architecture a of timefn is
  subtype short is time range 0 ns to 10 ns;
  function twice(t : time) return short is
  begin
    return 2 * t;
  end function;
  function half(t : time) return delay_length is
  begin
    return t / 2;
  end function;
begin
  process
  begin
    wait for twice(1 ns);
    report "a " & to_string(twice(3 ns)) & " " & to_string(half(4 ns) + 1 ns) & " " & to_string(now);
    wait for half(6 ns);
    report "b " & to_string(now);
    wait;
  end process;
end architecture;
