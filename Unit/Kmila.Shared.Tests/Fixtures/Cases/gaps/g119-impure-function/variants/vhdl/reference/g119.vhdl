-- G119: an impure function declared in an architecture (Kmila does not read the `impure` prefix there).
entity g119 is
  port (y : out integer);
end entity;

architecture sim of g119 is
  signal base : integer := 5;

  impure function next_value(k : integer) return integer is
  begin
    return base + k;
  end function;
begin
  process
  begin
    y <= next_value(2);
    wait;
  end process;
end architecture;
