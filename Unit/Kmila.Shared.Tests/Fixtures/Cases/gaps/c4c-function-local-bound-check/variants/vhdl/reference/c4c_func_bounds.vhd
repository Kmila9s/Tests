-- C4c: an assignment inside a function body checks the target's range, as in a process (GHDL: bound check failure).
entity c4c_func_bounds is
end entity;

architecture sim of c4c_func_bounds is
  function minus5(x : integer) return integer is
    variable v : natural;
  begin
    v := x - 5;
    return v;
  end function;
  signal y : integer := 0;
begin
  process
  begin
    y <= minus5(7);
    wait for 1 ns;
    y <= minus5(3);
    wait for 1 ns;
    wait;
  end process;
end architecture;
