-- G132: una función sin parámetros se llama sin paréntesis (`nowish`); GHDL da n = 9 (7 + 2).
entity t2 is end entity;
architecture sim of t2 is
  signal n : integer := 0;
  function nowish return integer is
  begin
    return 7;
  end function;
  function twice(x : integer) return integer is
  begin
    return 2 * x;
  end function;
begin
  process begin n <= nowish + twice(1); wait; end process;
end architecture;
