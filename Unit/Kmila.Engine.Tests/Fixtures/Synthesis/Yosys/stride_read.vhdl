-- v3.2.7 L8 (own design, MIT): a word read at k * 8 + i, with i from an unrolled loop (the get_addr of
-- 84_BusArbiter, 8-bit words). The index's low bits are constants, so each bit reads one of 4 words (k in 0 to 3), not
-- one of 32: yosys (opt_expr, peepopt shiftmul) maps a 4:1 multiplexer per bit, two SB_LUT4.
entity stride_read is
  port (clk : in bit; k : in integer range 0 to 3; arr : in bit_vector(31 downto 0); q : out bit_vector(7 downto 0));
end entity;
architecture rtl of stride_read is
  function get_word(m : integer; v : bit_vector) return bit_vector is
    variable result : bit_vector(7 downto 0);
  begin
    for i in 0 to 7 loop
      result(i) := v(m * 8 + i);
    end loop;
    return result;
  end function;
begin
  process (clk) begin
    if clk'event and clk = '1' then
      q <= get_word(k, arr);
    end if;
  end process;
end architecture;
