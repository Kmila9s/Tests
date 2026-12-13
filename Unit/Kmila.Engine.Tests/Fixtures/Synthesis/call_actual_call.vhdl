-- v3.2.7 L9 (own design, MIT; the add_bv(pc_reg, to_bv(4, ADDR_WIDTH)) of 76_ProgramCounter PCWithBTB): a user function
-- whose formal takes its range from an actual that is another call. Simulation matches GHDL; synthesis drew orv opaque
-- (its body had no shape until the actual's width is known).
entity argcall is
  generic (W : integer := 4);
  port (a : in bit_vector(W-1 downto 0); y1, y2 : out bit_vector(W-1 downto 0));
end entity;
architecture rtl of argcall is
  function to_bv(val : integer; width : integer) return bit_vector is
    variable result : bit_vector(width-1 downto 0);
    variable temp : integer := val;
  begin
    for i in 0 to width-1 loop
      if (temp mod 2) = 1 then result(i) := '1'; else result(i) := '0'; end if;
      temp := temp / 2;
    end loop;
    return result;
  end function;
  function orv(a, b : bit_vector) return bit_vector is
    variable result : bit_vector(a'range);
  begin
    for i in a'low to a'high loop
      result(i) := a(i) or b(i);
    end loop;
    return result;
  end function;
  constant FOUR : bit_vector(W-1 downto 0) := "0100";
begin
  y1 <= orv(a, FOUR);
  y2 <= orv(a, to_bv(4, W));
end architecture;
